using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// Proves the delete-flag skip (0x2A leading byte) is honored on ALL THREE readers, by value, for
    /// an INTERLEAVED live/deleted fixture (ROADMAP SC-3, TEST-04).
    ///
    /// Interleaving (live, deleted, live, deleted) instead of a trailing-only deleted record matters:
    /// a parser that simply dropped the last record for an unrelated reason would still pass a
    /// trailing-only fixture. Interleaving is what actually proves the skip is flag-driven.
    ///
    /// Deleted records carry DISTINCT, UNMISTAKABLE, non-zero field values (D-04) -- including one
    /// EXTREME 'N' value on each deleted record (one far above, one far below the live records' range)
    /// -- so that DbfFieldReader's Min/MaxValues would visibly move if the delete-flag skip failed.
    ///
    /// The fixture POCO is file-local (distinct from FieldTypeTests.FieldTypeRecord and
    /// OffsetSensitivityTests.OffsetFixtureRecord) to avoid a cross-file conflict within this wave.
    /// </summary>
    [TestClass]
    public class DeletedRecordTests
    {
        private static string? _dbfPath;

        /// <summary>File-local fixture POCO. Property names match DBF column names case-insensitively.</summary>
        internal class DeletedRecordRow
        {
            public int Qty { get; set; }
            public decimal Amt { get; set; }
            public string Code { get; set; } = string.Empty;
            public bool Active { get; set; }
        }

        [ClassInitialize]
        public static void ClassInitialize(TestContext _)
        {
            // QTY: 'N', count == 0 -- the only field DbfFieldReader tracks Min/MaxValues for.
            // Live values are 150 and 275. Deleted record 1 uses 999000 (far ABOVE); deleted record 3
            // uses 1 (far BELOW). If the delete-flag skip failed on any reader, either extreme would
            // visibly move the observed min/max or leak into the live-record output.
            _dbfPath = new DbfFileBuilder()
                .WithField("QTY", 'N', 6, 0)
                .WithField("AMT", 'N', 8, 2)
                .WithField("CODE", 'C', 6)
                .WithField("ACTIVE", 'L', 1)
                .WithRecord(false, 150, 25.50m, "AAA", true)               // record 0: LIVE
                .WithRecord(true, 999000, 11.11m, "XDEL1", true)           // record 1: DELETED (extreme high QTY)
                .WithRecord(false, 275, 88.75m, "BBB", false)              // record 2: LIVE
                .WithRecord(true, 1, 77.77m, "XDEL2", true)                // record 3: DELETED (extreme low QTY)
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
        public void ReadDbfGeneric_SkipsInterleavedDeletedRecords_SurvivingRecordsMatchLiveValuesByField()
        {
            List<DeletedRecordRow> result = DbfReader.ReadDbf<DeletedRecordRow>(_dbfPath!);

            Assert.AreEqual(2, result.Count, "Expected exactly the 2 LIVE records; both deleted records must be skipped.");

            // Record order is preserved: the two live records, in their original disk order.
            Assert.AreEqual(150, result[0].Qty);
            Assert.AreEqual(25.50m, result[0].Amt);
            Assert.AreEqual("AAA", result[0].Code); // ReadDbf<T>() trims 'C' (DbfReader.cs:124-125)
            Assert.AreEqual(true, result[0].Active);

            Assert.AreEqual(275, result[1].Qty);
            Assert.AreEqual(88.75m, result[1].Amt);
            Assert.AreEqual("BBB", result[1].Code);
            Assert.AreEqual(false, result[1].Active);

            // No surviving record carries any value belonging to a deleted record.
            foreach (DeletedRecordRow row in result)
            {
                Assert.AreNotEqual(999000, row.Qty);
                Assert.AreNotEqual(1, row.Qty);
                Assert.AreNotEqual("XDEL1", row.Code);
                Assert.AreNotEqual("XDEL2", row.Code);
            }
        }

        [TestMethod]
        public void ReadDbf_DataTablePath_SkipsInterleavedDeletedRecords_SurvivingRowsMatchLiveValuesByCell()
        {
            System.Data.DataTable dt = DbfReader.ReadDataTable(_dbfPath!);

            Assert.AreEqual(2, dt.Rows.Count, "Expected exactly the 2 LIVE rows; both deleted records must be skipped.");

            System.Data.DataRow row0 = dt.Rows[0];
            Assert.AreEqual(150L, row0["QTY"]);
            Assert.AreEqual(25.50m, row0["AMT"]);
            // DataTable path does NOT trim 'C' (DtDbfReader.cs:122) -- untrimmed, space-padded to width 6.
            Assert.AreEqual("AAA   ", row0["CODE"]);
            Assert.AreEqual(true, row0["ACTIVE"]);

            System.Data.DataRow row1 = dt.Rows[1];
            Assert.AreEqual(275L, row1["QTY"]);
            Assert.AreEqual(88.75m, row1["AMT"]);
            Assert.AreEqual("BBB   ", row1["CODE"]);
            Assert.AreEqual(false, row1["ACTIVE"]);

            foreach (System.Data.DataRow row in dt.Rows)
            {
                Assert.AreNotEqual(999000L, row["QTY"]);
                Assert.AreNotEqual(1L, row["QTY"]);
            }
        }

        [TestMethod]
        public void DbfFieldReader_ExcludesDeletedRecordsExtremeValues_FromMinMax()
        {
            var fieldReader = new DbfFieldReader();
            fieldReader.ReadDbf(_dbfPath!);

            // QTY is the only 'N' field with count == 0, so it is the only one DbfFieldReader tracks.
            Assert.IsTrue(fieldReader.MinValues.ContainsKey("QTY"));
            Assert.IsTrue(fieldReader.MaxValues.ContainsKey("QTY"));

            // If the delete-flag skip failed on this reader, MinValues["QTY"] would be 1 (or lower)
            // and MaxValues["QTY"] would be 999000 -- both unmistakably outside the live 150-275 range.
            Assert.AreEqual(150L, fieldReader.MinValues["QTY"]);
            Assert.AreEqual(275L, fieldReader.MaxValues["QTY"]);
        }
    }
}
