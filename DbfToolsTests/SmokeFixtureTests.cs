using System.Data;
using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// Tamper-evidence and content-pin tests for the committed DbfToolsTests/smoke.dbf fixture
    /// (TOOLS-03; T-05-13, T-05-14).
    ///
    /// smoke.dbf exists because DbfToCsv's DataTable reader path cannot read the existing
    /// sample.dbf fixture: sample.dbf's ASD column is a Memo ('M') field and DbfReader.ReadDataTable
    /// correctly throws DbfFormatException(UnsupportedFieldType) on it -- deliberate, correct
    /// behavior (see DbfTools/DtDbfReader.cs) that this plan must not touch. smoke.dbf is a
    /// synthetic, memo-free, 5-field fixture built entirely by DbfFileBuilder from the literal spec
    /// declared in <see cref="BuildSmokeSpec"/> below -- no real Aloha POS data is ever read,
    /// copied, or committed (PROJECT.md: no PII in git; git history is permanent).
    /// </summary>
    [TestClass]
    public class SmokeFixtureTests
    {
        /// <summary>
        /// Single source of truth for the smoke.dbf spec (T-05-13): 5 fields covering every type
        /// DbfToCsv must render (two 'N' widths/scales, 'C', 'D', 'L'), 3 records of which exactly
        /// one is delete-flagged (2 must survive), and distinct/non-zero/non-repeating values so a
        /// misaligned or truncated read cannot coincidentally still assert true.
        /// </summary>
        private static DbfFileBuilder BuildSmokeSpec()
        {
            return new DbfFileBuilder()
                .WithUpdateDate(26, 7, 14) // pinned explicitly (not relied on as a default) so Build() stays byte-deterministic
                .WithField("CUST_NO", 'N', 6, 0)
                .WithField("NAME", 'C', 20)
                .WithField("BALANCE", 'N', 9, 2)
                .WithField("OPENED", 'D', 8)
                .WithField("ACTIVE", 'L', 1)
                .WithRecord(false, 100234, "Anchor Bay Trading", 1250.75m, new DateTime(2019, 3, 14), true)
                .WithRecord(true, 555555, "Deleted Ghost Corp", 9999.99m, new DateTime(2001, 1, 1), false)
                .WithRecord(false, 317890, "Blue Heron Supply", 42.10m, new DateTime(2022, 11, 30), false);
        }

        private static string ResolveSmokeDbfPath()
        {
            // Resolve next to the test DLL (CopyToOutputDirectory below), not a machine-specific
            // absolute path -- same pattern as DbfToolTests.TestReadDbf (TEST-08, D-11).
            string path = Path.Combine(AppContext.BaseDirectory, "smoke.dbf");
            Assert.IsTrue(File.Exists(path),
                $"Expected fixture at {path} - check DbfToolsTests.csproj CopyToOutputDirectory for smoke.dbf.");
            return path;
        }

        [TestMethod]
        public void SmokeDbf_MatchesDbfFileBuilderOutput_TamperEvidence()
        {
            byte[] committed = File.ReadAllBytes(ResolveSmokeDbfPath());
            byte[] rebuilt = BuildSmokeSpec().Build();

            CollectionAssert.AreEqual(rebuilt, committed,
                "DbfToolsTests/smoke.dbf no longer matches DbfFileBuilder's output for the spec declared in " +
                "BuildSmokeSpec() -- the committed fixture has drifted into an unexplained blob.");
        }

        [TestMethod]
        public void SmokeDbf_ReadDataTable_PinsColumnsAndSurvivingRows()
        {
            DataTable table = DbfReader.ReadDataTable(ResolveSmokeDbfPath());

            Assert.AreEqual(5, table.Columns.Count);
            Assert.AreEqual("CUST_NO", table.Columns[0].ColumnName);
            Assert.AreEqual("NAME", table.Columns[1].ColumnName);
            Assert.AreEqual("BALANCE", table.Columns[2].ColumnName);
            Assert.AreEqual("OPENED", table.Columns[3].ColumnName);
            Assert.AreEqual("ACTIVE", table.Columns[4].ColumnName);

            // THROWAWAY RED-TEST COMMIT (06-05 Task 3, CI-05 proof) -- deliberately wrong expected
            // row count (3 instead of 2). This commit WILL BE REVERTED immediately after the
            // v0.0.0-redtest1 tag's CI run is observed. Do not merge; do not build on this state.
            // The header declares 3 records; the middle one is delete-flagged, so exactly 2 survive.
            Assert.AreEqual(3, table.Rows.Count);

            DataRow row0 = table.Rows[0];
            Assert.AreEqual(100234L, row0["CUST_NO"]);
            // ReadDataTable's 'C' path does NOT trim (unlike ReadDbf<T>()) -- assert the full
            // fixed-width, space-padded value, matching DataTableReaderTests' documented divergence.
            Assert.AreEqual("Anchor Bay Trading".PadRight(20), row0["NAME"]);
            Assert.AreEqual(1250.75m, row0["BALANCE"]);
            Assert.AreEqual(new DateTime(2019, 3, 14), row0["OPENED"]);
            Assert.AreEqual(true, row0["ACTIVE"]);

            DataRow row1 = table.Rows[1];
            Assert.AreEqual(317890L, row1["CUST_NO"]);
            Assert.AreEqual("Blue Heron Supply".PadRight(20), row1["NAME"]);
            Assert.AreEqual(42.10m, row1["BALANCE"]);
            Assert.AreEqual(new DateTime(2022, 11, 30), row1["OPENED"]);
            Assert.AreEqual(false, row1["ACTIVE"]);
        }
    }
}
