using System.Globalization;
using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// Pins the exact per-field value ReadDbf&lt;T&gt;() produces for every field type it currently
    /// handles ('N', 'C', 'D', 'F', 'L') across one heterogeneous, non-sentinel, multi-record fixture
    /// (D-01, D-04, TEST-02, TEST-03; ROADMAP SC-1).
    ///
    /// 'T' is deliberately NOT included here -- the parser has no 'T' case yet (Defect A, fixed in
    /// plan 08); adding a 'T' column here would silently misalign every field that follows it in the
    /// record buffer. It is added to this file in plan 08, after the fix lands (D-05).
    ///
    /// The fixture POCO is declared file-local (not shared with OffsetSensitivityTests.cs or any other
    /// Phase 1 test file) to avoid a cross-file conflict within the same execution wave.
    /// </summary>
    [TestClass]
    public class FieldTypeTests
    {
        private static string? _dbfPath;

        /// <summary>File-local fixture POCO. Property names match DBF column names case-insensitively
        /// (the parser resolves properties via BindingFlags.IgnoreCase | Public | Instance).</summary>
        internal class FieldTypeRecord
        {
            public int Qty { get; set; }
            public decimal Amount { get; set; }
            public string Code { get; set; } = string.Empty;
            public string Descr { get; set; } = string.Empty;
            public DateTime Adate { get; set; }
            public double Rate { get; set; }
            public bool Active { get; set; }
        }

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
                .WithField("RATE", 'F', 10, 2)    // double property via 'F'
                .WithField("ACTIVE", 'L', 1)      // bool property via 'L'
                .WithRecord(false, 407, 1234.56m, "AB1", "Widget One", new DateTime(2020, 1, 15), 12.50, true)
                .WithRecord(false, 918, 2789.03m, "CD2", "Gizmo Two", new DateTime(2021, 6, 22), 45.75, false)
                .WithRecord(false, 526, 3456.78m, "EF3", "Gadget Three", new DateTime(2022, 11, 30), 91.99, true)
                .BuildToTempFile();
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            if (_dbfPath != null && File.Exists(_dbfPath))
            {
                File.Delete(_dbfPath);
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

            // 'F' into a double property.
            Assert.AreEqual(expectedRate, record.Rate, 0.0001);

            // 'L' -- only 'Y' maps to true (DbfReader.cs:185); everything else (including 'N') is false.
            Assert.AreEqual(expectedActive, record.Active);
        }
    }
}
