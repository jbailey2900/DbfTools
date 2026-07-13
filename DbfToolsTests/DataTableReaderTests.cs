using System.Data;
using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// Pins the ReadDbf() -> DataTable path's inferred column TYPES and per-cell VALUES for a
    /// heterogeneous, non-sentinel fixture (D-01, D-04, TEST-05; ROADMAP SC-3).
    ///
    /// This path is the reference implementation for 'T' (timestamp): DtDbfReader.cs:145-152 already
    /// decodes 'T' correctly via julianToDateTime + AddTicks, unlike ReadDbf&lt;T&gt;(), which has no
    /// 'T' case at all until plan 08's Defect A fix. TStamp0/TStamp1 pinned below are the exact target
    /// plan 08 must reproduce in DbfReader.cs.
    ///
    /// 'C' Trim divergence (pinned, NOT fixed, per D-01): DtDbfReader.cs:122 does not call .Trim(),
    /// unlike DbfReader.cs:124-125 which does (see FieldTypeTests.cs, which pins the trimmed variant
    /// for ReadDbf&lt;T&gt;()). Two distinct expected-string constants exist below -- untrimmed (asserted
    /// against this path's cells) and trimmed-for-contrast (never asserted against a DataTable cell,
    /// only tied back to the untrimmed constant via .Trim() to document the relationship).
    ///
    /// 'D' divergent-default behavior: DtDbfReader.cs defaults every 'D' cell to DBNull.Value and only
    /// assigns a DateTime when the parsed year is > 1900 (line 134). Record 0's ADATE (year 2023)
    /// exercises the normal branch; Record 1's ADATE (year 1899) exercises and pins the DBNull.Value
    /// branch.
    ///
    /// 'N' column-type inference SAMPLES only the first record's raw bytes (DtDbfReader.cs:58) to
    /// choose long vs decimal. This fixture keeps both 'N'/'F' fields well-formed for that sample
    /// (count>0 with a decimal point, or count==0 with no decimal point) -- the non-exhaustive
    /// pathological case is pinned separately in plan 07's KnownDefects, not here (T-01-06).
    /// </summary>
    [TestClass]
    public class DataTableReaderTests
    {
        // 'C' Trim divergence constants (see class comment).
        private const string ExpectedCodeRecord0Untrimmed = "AB    ";
        private const string ExpectedCodeRecord0TrimmedForContrast = "AB";
        private const string ExpectedCodeRecord1Untrimmed = "ZQ    ";

        private static string? _dbfPath;
        private static DataTable? _table;

        [ClassInitialize]
        public static void ClassInitialize(TestContext _)
        {
            _dbfPath = new DbfFileBuilder()
                .WithField("QTY", 'N', 5, 0)       // count == 0, no '.' in sampled first record -> long
                .WithField("AMOUNT", 'N', 9, 2)    // count > 0 -> decimal
                .WithField("CODE", 'C', 6)         // padded 'C', UNTRIMMED on this path
                .WithField("ADATE", 'D', 8)        // fixed 8-byte YYYYMMDD; DBNull rule pinned on record 1
                .WithField("TSTAMP", 'T', 8)       // binary Julian day + ms-since-midnight, 8 raw bytes
                .WithField("ACTIVE", 'L', 1)
                .WithField("RATE", 'F', 10, 2)
                .WithRecord(false, 1200, 305.75m, "AB", new DateTime(2023, 5, 10), new DateTime(2023, 5, 10, 14, 30, 0), true, 12.25)
                .WithRecord(false, 845, 99.10m, "ZQ", new DateTime(1899, 12, 31), new DateTime(2024, 1, 1, 9, 15, 0), false, 88.40)
                .BuildToTempFile();

            _table = DbfReader.ReadDataTable(_dbfPath);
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
        public void ReadDbf_InfersExactColumnCountAndTypes()
        {
            Assert.IsNotNull(_table);
            Assert.AreEqual(7, _table!.Columns.Count);

            Assert.AreEqual(typeof(long), _table.Columns["QTY"]!.DataType);
            Assert.AreEqual(typeof(decimal), _table.Columns["AMOUNT"]!.DataType);
            Assert.AreEqual(typeof(string), _table.Columns["CODE"]!.DataType);
            Assert.AreEqual(typeof(DateTime), _table.Columns["ADATE"]!.DataType);
            Assert.AreEqual(typeof(DateTime), _table.Columns["TSTAMP"]!.DataType);
            Assert.AreEqual(typeof(bool), _table.Columns["ACTIVE"]!.DataType);
            Assert.AreEqual(typeof(double), _table.Columns["RATE"]!.DataType);
        }

        [TestMethod]
        public void ReadDbf_ReturnsExactRowCount()
        {
            Assert.IsNotNull(_table);
            Assert.AreEqual(2, _table!.Rows.Count);
        }

        [TestMethod]
        public void ReadDbf_Record0_AssertsExactCellValuesByType()
        {
            DataRow row = _table!.Rows[0];

            Assert.AreEqual(1200L, row["QTY"]);
            Assert.AreEqual(305.75m, row["AMOUNT"]);
            Assert.AreEqual(ExpectedCodeRecord0Untrimmed, row["CODE"]);
            Assert.AreEqual(new DateTime(2023, 5, 10), row["ADATE"]);
            Assert.AreEqual(new DateTime(2023, 5, 10, 14, 30, 0), row["TSTAMP"]);
            Assert.AreEqual(true, row["ACTIVE"]);
            Assert.AreEqual(12.25, (double)row["RATE"], 0.0001);

            // Ties the untrimmed constant back to the trimmed-for-contrast one: same underlying bytes,
            // different behavior per reader (DbfReader.cs:124-125 trims; DtDbfReader.cs:122 does not).
            Assert.AreEqual(ExpectedCodeRecord0TrimmedForContrast, ExpectedCodeRecord0Untrimmed.Trim());
        }

        [TestMethod]
        public void ReadDbf_Record1_PinsDBNullDateAndUntrimmedCode()
        {
            DataRow row = _table!.Rows[1];

            Assert.AreEqual(845L, row["QTY"]);
            Assert.AreEqual(99.10m, row["AMOUNT"]);
            Assert.AreEqual(ExpectedCodeRecord1Untrimmed, row["CODE"]);

            // Year 1899 is <= 1900, so DtDbfReader.cs never overwrites the DBNull.Value default (line 129/134).
            Assert.AreEqual(DBNull.Value, row["ADATE"]);

            Assert.AreEqual(new DateTime(2024, 1, 1, 9, 15, 0), row["TSTAMP"]);
            Assert.AreEqual(false, row["ACTIVE"]);
            Assert.AreEqual(88.40, (double)row["RATE"], 0.0001);
        }
    }
}
