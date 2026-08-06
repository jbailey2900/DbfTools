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
    }
}
