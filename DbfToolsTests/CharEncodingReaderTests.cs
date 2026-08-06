using System.Data;
using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// End-to-end proof (ENC-01, ENC-03, ENC-04) that a raw non-ASCII byte, stated literally on disk
    /// by the fixture builder, decodes to the correct Unicode char through
    /// <see cref="DbfReader.ReadDbf{T}(string)"/> -- the tracer's whole path: fixture -> header byte
    /// -> <see cref="DbfReader.ResolveCharEncoding"/> -> the 'C' arm -> the decoded property.
    /// </summary>
    [TestClass]
    public class CharEncodingReaderTests
    {
        /// <summary>File-local fixture POCO mirroring the real NCR Aloha ITM.DBF.LONGNAME C(25) column.</summary>
        internal class CharRecord
        {
            public string LONGNAME { get; set; } = string.Empty;
        }

        /// <summary>File-local fixture POCO for the ENC-09 adjacency case (plan 14-02, Task 1.3).</summary>
        internal class AdjacencyRecord
        {
            public string NAME { get; set; } = string.Empty;
            public int QTY { get; set; }
            public DateTime WHEN { get; set; }
        }

        [TestMethod]
        public void Cp1252Fallback_NonAsciiBytesStatedOnDisk_DecodeToCorrectCharsThroughReadDbfGeneric()
        {
            // Byte choice is load-bearing (see plan notes): 0x91 -> U+2018, 0xA0 -> U+00A0 are the
            // shipped cp1252 table values, bracketed by 0x41 ('A') / 0x42 ('B') so both target bytes
            // are INTERIOR and survive .Trim() -- only the trailing 0x20 padding is stripped.
            //
            // No WithLanguage() call: leaving the header language byte at its 0x00 default is
            // deliberately the ENC-04 cp1252-fallback path, which is the path Crossbow's real Aloha
            // files take.
            string path = new DbfFileBuilder()
                .WithField("LONGNAME", 'C', 25)
                .WithRecord(false, new byte[] { 0x41, 0x91, 0xA0, 0x42 })
                .BuildToTempFile();

            try
            {
                List<CharRecord> records = DbfReader.ReadDbf<CharRecord>(path);

                Assert.AreEqual(1, records.Count);

                // Written with explicit escape sequences, never pasted glyphs -- a pasted no-break
                // space is visually indistinguishable from an ordinary space in a diff.
                Assert.AreEqual("A\u2018\u00A0B", records[0].LONGNAME);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void Cp1252Fallback_NonAsciiBytesStatedOnDisk_DecodeToCorrectCharsThroughReadDataTable()
        {
            // Same fixture shape as the generic-path tracer above (ENC-01, ENC-08): a width-25 'C'
            // field carrying 0x41 0x91 0xA0 0x42, no WithLanguage() call so the header stays at its
            // 0x00 default (the cp1252-fallback path). Unlike the generic reader, ReadDataTable does
            // NOT trim (ENC-10), so the cell is the full declared width: 4 content chars + 21 spaces.
            string path = new DbfFileBuilder()
                .WithField("LONGNAME", 'C', 25)
                .WithRecord(false, new byte[] { 0x41, 0x91, 0xA0, 0x42 })
                .BuildToTempFile();

            try
            {
                DataTable table = DbfReader.ReadDataTable(path);

                Assert.AreEqual(1, table.Rows.Count);

                // Padding count is visible in the assertion itself, not hidden behind a PadRight call
                // whose width could silently drift from the fixture's declared field length.
                string expected = "A\u2018\u00A0B" + new string(' ', 21);
                Assert.AreEqual(25, expected.Length);
                Assert.AreEqual(expected, table.Rows[0]["LONGNAME"]);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void Cp1252Fallback_SameFile_TrimSplitDivergesBetweenGenericAndDataTablePaths()
        {
            // ENC-10: one fixture, both readers, in a single test -- so the trim/no-trim split cannot
            // silently drift apart into two unrelated assertions across two different tests.
            string path = new DbfFileBuilder()
                .WithField("LONGNAME", 'C', 25)
                .WithRecord(false, new byte[] { 0x41, 0x91, 0xA0, 0x42 })
                .BuildToTempFile();

            try
            {
                List<CharRecord> generic = DbfReader.ReadDbf<CharRecord>(path);
                DataTable dataTable = DbfReader.ReadDataTable(path);

                // Same four decoded chars through both paths...
                Assert.AreEqual("A\u2018\u00A0B", generic[0].LONGNAME);
                Assert.IsTrue(((string)dataTable.Rows[0]["LONGNAME"]).StartsWith("A\u2018\u00A0B", StringComparison.Ordinal));

                // ...but they disagree only on padding: generic trims to length 4, DataTable keeps the
                // full declared width of 25.
                Assert.AreEqual(4, generic[0].LONGNAME.Length);
                Assert.AreEqual(25, ((string)dataTable.Rows[0]["LONGNAME"]).Length);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void NonAsciiCharField_FollowedByNumericAndDateFields_CursorStaysAlignedThroughBothReaders()
        {
            // ENC-09 adjacency: a 'C' field carrying a byte above 0x7F, immediately followed by an 'N'
            // field and a 'D' field. Proves the 'C' arm consumes exactly fieldLen bytes through the
            // resolved encoding so the record cursor reaches the numeric/date arms at the same byte
            // offsets as before the decode change -- a regression guard against cursor desync.
            string path = new DbfFileBuilder()
                .WithField("NAME", 'C', 10)
                .WithField("QTY", 'N', 5)
                .WithField("WHEN", 'D', 8)
                .WithRecord(false, new byte[] { 0x41, 0x91, 0xA0, 0x42 }, 12345, new DateTime(2024, 3, 15))
                .BuildToTempFile();

            try
            {
                List<AdjacencyRecord> generic = DbfReader.ReadDbf<AdjacencyRecord>(path);
                Assert.AreEqual(1, generic.Count);
                Assert.AreEqual(12345, generic[0].QTY);
                Assert.AreEqual(new DateTime(2024, 3, 15), generic[0].WHEN);

                DataTable dataTable = DbfReader.ReadDataTable(path);
                Assert.AreEqual(1, dataTable.Rows.Count);
                Assert.AreEqual(12345L, dataTable.Rows[0]["QTY"]);
                Assert.AreEqual(new DateTime(2024, 3, 15), dataTable.Rows[0]["WHEN"]);
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
