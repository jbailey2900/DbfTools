using System.Text;
using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// Verifies <see cref="DbfEncodings.Cp1252"/> -- the public surface a consumer actually gets --
    /// decodes and encodes identically to an independent BCL oracle across the full 0x00-0xFF byte
    /// range, on both the net10.0 and net48 legs. Every assertion reads through
    /// <see cref="DbfEncodings.Cp1252"/>, never through <c>CodePageTables</c> or
    /// <c>SingleByteEncoding</c> directly (D-13-03).
    /// </summary>
    [TestClass]
    public class SingleByteEncodingTests
    {
        [TestMethod]
        public void Cp1252_DecodesIdenticallyToOracle_AllBytes()
        {
            Encoding oracle = EncodingOracle.Strict(1252);
            for (int b = 0; b <= 0xFF; b++)
            {
                string expected = oracle.GetString(new[] { (byte)b });
                string actual = DbfEncodings.Cp1252.GetString(new[] { (byte)b });
                Assert.AreEqual(expected, actual, $"byte 0x{b:X2}");
            }
        }

        [TestMethod]
        public void Cp1252_EncodesIdenticallyToOracle_AllTableChars()
        {
            Encoding oracle = EncodingOracle.Strict(1252);
            for (int b = 0; b <= 0xFF; b++)
            {
                char c = oracle.GetString(new[] { (byte)b })[0];
                byte[] expected = oracle.GetBytes(new[] { c });
                byte[] actual = DbfEncodings.Cp1252.GetBytes(new[] { c });
                CollectionAssert.AreEqual(expected, actual, $"char from byte 0x{b:X2}");
            }
        }

        [TestMethod]
        public void Cp1252_RoundTrips_AllBytes_NoAsymmetry()
        {
            for (int b = 0; b <= 0xFF; b++)
            {
                string decoded = DbfEncodings.Cp1252.GetString(new[] { (byte)b });
                byte[] reEncoded = DbfEncodings.Cp1252.GetBytes(decoded);

                Assert.AreEqual(1, reEncoded.Length, $"byte 0x{b:X2}");
                Assert.AreEqual((byte)b, reEncoded[0], $"byte 0x{b:X2}");
            }
        }

        [TestMethod]
        public void Cp1252_UnmappableChar_EncodesToQuestionMark()
        {
            // U+0100 is not present in the cp1252 table (verified probe value per 13-RESEARCH.md).
            byte[] bytes = DbfEncodings.Cp1252.GetBytes(new[] { '\u0100' });

            Assert.AreEqual(1, bytes.Length);
            Assert.AreEqual((byte)0x3F, bytes[0]);
        }

        [TestMethod]
        public void Cp1252_ZeroLengthInput_IsNotSpecialCased()
        {
            Assert.AreEqual(string.Empty, DbfEncodings.Cp1252.GetString(new byte[0]));
            Assert.AreEqual(0, DbfEncodings.Cp1252.GetBytes(string.Empty).Length);
        }

        [TestMethod]
        public void Cp1252_CharCountAndByteCount_AreOneToOne()
        {
            char[] chars = "Hello, world!".ToCharArray();
            byte[] bytes = DbfEncodings.Cp1252.GetBytes(chars);

            Assert.AreEqual(chars.Length, DbfEncodings.Cp1252.GetByteCount(chars, 0, chars.Length));
            Assert.AreEqual(bytes.Length, DbfEncodings.Cp1252.GetCharCount(bytes, 0, bytes.Length));
        }

        [TestMethod]
        public void Cp1252_ReportsExpectedMetadata()
        {
            Assert.IsTrue(DbfEncodings.Cp1252.IsSingleByte);
            Assert.AreEqual(1252, DbfEncodings.Cp1252.CodePage);
            Assert.AreEqual("windows-1252", DbfEncodings.Cp1252.WebName);
        }
    }
}
