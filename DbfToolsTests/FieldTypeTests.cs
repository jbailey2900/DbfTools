using System.Data;
using System.Globalization;
using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// Pins the exact per-field value ReadDbf&lt;T&gt;() produces for every field type the parser
    /// handles -- 'N', 'C', 'D', 'F', 'L', AND 'T' -- across one heterogeneous, non-sentinel,
    /// multi-record fixture (D-01, D-04, TEST-02, TEST-03; ROADMAP SC-1, satisfied in full).
    ///
    /// 'T' was added here in plan 08, after plan 08's Defect A fix landed (D-05 step 4). TSTAMP is
    /// placed in the MIDDLE of the record (between ADATE and RATE), not at the end -- a 'T' column at
    /// the end would prove nothing, because a zero-byte read has nothing left to misalign. Placing it
    /// mid-record and asserting RATE/ACTIVE afterward still parse correctly is what proves the fix's
    /// 8-byte consumption is exactly right.
    ///
    /// The fixture POCO is declared file-local (not shared with OffsetSensitivityTests.cs or any other
    /// Phase 1 test file) to avoid a cross-file conflict within the same execution wave.
    /// </summary>
    [TestClass]
    public class FieldTypeTests
    {
        private static string? _dbfPath;
        private static string? _toleranceDbfPath;
        private static DataTable? _table;

        /// <summary>File-local fixture POCO. Property names match DBF column names case-insensitively
        /// (the parser resolves properties via BindingFlags.IgnoreCase | Public | Instance).</summary>
        internal class FieldTypeRecord
        {
            public int Qty { get; set; }
            public decimal Amount { get; set; }
            public string Code { get; set; } = string.Empty;
            public string Descr { get; set; } = string.Empty;
            public DateTime Adate { get; set; }
            public DateTime Tstamp { get; set; }
            public double Rate { get; set; }
            public bool Active { get; set; }
        }

        /// <summary>File-local fixture POCO for the unmapped-column tolerance test. Deliberately omits
        /// a property for the fixture's middle "UNDECLARED" column.</summary>
        internal class UnmappedColumnToleranceRecord
        {
            public string First { get; set; } = string.Empty;
            public string Third { get; set; } = string.Empty;
        }

        /// <summary>Expected TSTAMP value per record, indexed by recordIndex -- kept out of the
        /// [DataRow] attributes because DateTime is not a compile-time constant.</summary>
        private static readonly DateTime[] ExpectedTstamps =
        {
            new DateTime(2020, 1, 15, 8, 15, 30),
            new DateTime(2021, 6, 22, 17, 45, 10),
            new DateTime(2022, 11, 30, 23, 5, 59),
        };

        [ClassInitialize]
        public static void ClassInitialize(TestContext _)
        {
            // Field lengths deliberately vary between adjacent fields of the same type ('N' 4 vs 8,
            // 'C' 5 vs 12) per D-04/TEST-03 -- equal-length adjacent fields would make some
            // misalignments invisible. Every value below is distinct, non-zero, and non-repeating
            // across both fields and records; ACTIVE alternates true/false/true so a column that is
            // always 'Y' never sneaks in and defeats offset sensitivity elsewhere in the phase.
            _dbfPath = new DbfFileBuilder()
                .WithField("QTY", 'N', 4, 0)      // int property; short 'N' field
                .WithField("AMOUNT", 'N', 8, 2)   // decimal property; wider 'N' field with decimals
                .WithField("CODE", 'C', 5)        // short 'C' field, needs right-padding
                .WithField("DESCR", 'C', 12)      // wider 'C' field, mixed padding needs
                .WithField("ADATE", 'D', 8)        // fixed-width date, YYYYMMDD
                .WithField("TSTAMP", 'T', 8)       // 8 raw bytes: Julian day + ms-since-midnight, placed
                                                    // mid-record so RATE/ACTIVE prove the cursor lands
                                                    // exactly right after it
                .WithField("RATE", 'F', 10, 2)    // double property via 'F'
                .WithField("ACTIVE", 'L', 1)      // bool property via 'L'
                .WithRecord(false, 407, 1234.56m, "AB1", "Widget One", new DateTime(2020, 1, 15), ExpectedTstamps[0], 12.50, true)
                .WithRecord(false, 918, 2789.03m, "CD2", "Gizmo Two", new DateTime(2021, 6, 22), ExpectedTstamps[1], 45.75, false)
                .WithRecord(false, 526, 3456.78m, "EF3", "Gadget Three", new DateTime(2022, 11, 30), ExpectedTstamps[2], 91.99, true)
                .BuildToTempFile();

            _table = DbfReader.ReadDataTable(_dbfPath);

            // Unmapped-column tolerance fixture (positive statement of the general guarantee Defect
            // B's now-fixed pins prove specifically): a middle column the POCO does not declare must
            // not desync the fields that follow it.
            _toleranceDbfPath = new DbfFileBuilder()
                .WithField("FIRST", 'C', 6)
                .WithField("UNDECLARED", 'C', 5)
                .WithField("THIRD", 'C', 6)
                .WithRecord(false, "ALPHA1", "XXXXX", "OMEGA1")
                .BuildToTempFile();
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            foreach (string? path in new[] { _dbfPath, _toleranceDbfPath })
            {
                if (path != null && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }

        [TestMethod]
        [DataRow(0, 407, "1234.56", "AB1", "Widget One", 2020, 1, 15, 12.50, true, DisplayName = "Record 0")]
        [DataRow(1, 918, "2789.03", "CD2", "Gizmo Two", 2021, 6, 22, 45.75, false, DisplayName = "Record 1")]
        [DataRow(2, 526, "3456.78", "EF3", "Gadget Three", 2022, 11, 30, 91.99, true, DisplayName = "Record 2")]
        public void ReadDbf_AssertsExactFieldValuesPerRecord(
            int recordIndex,
            int expectedQty,
            string expectedAmount,
            string expectedCode,
            string expectedDescr,
            int expectedYear,
            int expectedMonth,
            int expectedDay,
            double expectedRate,
            bool expectedActive)
        {
            List<FieldTypeRecord> records = DbfReader.ReadDbf<FieldTypeRecord>(_dbfPath!);

            Assert.AreEqual(3, records.Count, "Expected all 3 non-deleted records to parse.");

            FieldTypeRecord record = records[recordIndex];

            // 'N' into an int property.
            Assert.AreEqual(expectedQty, record.Qty);

            // 'N' into a decimal property. Compared via decimal.Parse (not a double literal) to avoid
            // binary floating-point rounding noise when asserting exact currency-shaped values.
            decimal expectedAmountDecimal = decimal.Parse(expectedAmount, CultureInfo.InvariantCulture);
            Assert.AreEqual(expectedAmountDecimal, record.Amount);

            // 'C' values come back TRIMMED from ReadDbf<T>() (DbfReader.cs:124-125) -- pinning that
            // behavior as-is per D-01, not fixing it here. The DataTable path does NOT trim (plan 04).
            Assert.AreEqual(expectedCode, record.Code);
            Assert.AreEqual(expectedDescr, record.Descr);

            // 'D' -- YYYYMMDD parsed into a DateTime.
            Assert.AreEqual(new DateTime(expectedYear, expectedMonth, expectedDay), record.Adate);

            // 'T' -- exact DateTime (date AND time-of-day) via the 'T' case added by plan 08's
            // Defect A fix. TSTAMP sits between ADATE and RATE, so getting this right is what proves
            // the fix reads exactly 8 bytes.
            Assert.AreEqual(ExpectedTstamps[recordIndex], record.Tstamp);

            // Fields AFTER TSTAMP still hold their own written values -- proof the 8-byte 'T'
            // consumption did not misalign anything downstream.
            // 'F' into a double property.
            Assert.AreEqual(expectedRate, record.Rate, 0.0001);

            // 'L' -- only 'Y' maps to true (DbfReader.cs:185); everything else (including 'N') is false.
            Assert.AreEqual(expectedActive, record.Active);

            // Cross-check: ReadDbf<T>() and the DataTable path agree on TSTAMP for the same bytes.
            Assert.AreEqual(ExpectedTstamps[recordIndex], (DateTime)_table!.Rows[recordIndex]["TSTAMP"]);
        }

        [TestMethod]
        public void ReadDbf_ToleratesUnmappedColumn_DeclaredPropertiesStillReadCorrectly()
        {
            // Positive statement of the general guarantee: a column the POCO does not declare
            // ("UNDECLARED", 5 bytes, sitting between FIRST and THIRD) must not desync the fields
            // that follow it. Plan 07's (now-fixed) Defect B pins in KnownDefectsTests.cs prove the
            // specific misalignment is gone; this test states the guarantee a future reader will
            // actually look for when asking "does this parser handle extra columns?" -- a live
            // question, since Crossbow's model classes do not declare every column of every real
            // Aloha table.
            List<UnmappedColumnToleranceRecord> records =
                DbfReader.ReadDbf<UnmappedColumnToleranceRecord>(_toleranceDbfPath!);

            Assert.AreEqual(1, records.Count);
            Assert.AreEqual("ALPHA1", records[0].First);
            Assert.AreEqual("OMEGA1", records[0].Third);
        }
    }
}
