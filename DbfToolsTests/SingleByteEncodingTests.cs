using System;
using System.Collections.Generic;
using System.Text;
using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// Verifies all three shipped <see cref="DbfEncodings"/> public statics -- the surface a
    /// consumer actually gets -- decode and encode identically to an independent BCL oracle across
    /// the full 0x00-0xFF byte range, on both the net10.0 and net48 legs. Every assertion reads
    /// through the public <see cref="DbfEncodings"/> statics, never through any internal
    /// implementation type directly (D-13-03).
    /// </summary>
    [TestClass]
    public class SingleByteEncodingTests
    {
        /// <summary>
        /// Maps a codepage number to its public <see cref="DbfEncodings"/> static. Kept private so
        /// every assertion in this class reads only the public surface (D-13-03) -- never an
        /// internal implementation type directly, which would make the assertion circular against
        /// the exact thing under test.
        /// </summary>
        private static Encoding GetPublicEncoding(int codePage)
        {
            switch (codePage)
            {
                case 1252:
                    return DbfEncodings.Cp1252;
                case 437:
                    return DbfEncodings.Cp437;
                case 850:
                    return DbfEncodings.Cp850;
                default:
                    throw new ArgumentOutOfRangeException(nameof(codePage), codePage, "Unrecognised codepage in test data row.");
            }
        }

        [TestMethod]
        [DataRow(1252)]
        [DataRow(437)]
        [DataRow(850)]
        public void DecodesIdenticallyToOracle_AllBytes(int codePage)
        {
            Encoding oracle = EncodingOracle.Strict(codePage);
            Encoding actualEncoding = GetPublicEncoding(codePage);

            for (int b = 0; b <= 0xFF; b++)
            {
                string expected = oracle.GetString(new[] { (byte)b });
                string actual = actualEncoding.GetString(new[] { (byte)b });
                Assert.AreEqual(expected, actual, $"codepage {codePage}, byte 0x{b:X2}");
            }
        }

        [TestMethod]
        [DataRow(1252)]
        [DataRow(437)]
        [DataRow(850)]
        public void EncodesIdenticallyToOracle_AllTableChars(int codePage)
        {
            Encoding oracle = EncodingOracle.Strict(codePage);
            Encoding actualEncoding = GetPublicEncoding(codePage);

            for (int b = 0; b <= 0xFF; b++)
            {
                char c = oracle.GetString(new[] { (byte)b })[0];
                byte[] expected = oracle.GetBytes(new[] { c });
                byte[] actual = actualEncoding.GetBytes(new[] { c });
                CollectionAssert.AreEqual(expected, actual, $"codepage {codePage}, char from byte 0x{b:X2}");
            }
        }

        [TestMethod]
        [DataRow(1252)]
        [DataRow(437)]
        [DataRow(850)]
        public void RoundTrips_AllBytes_NoAsymmetry(int codePage)
        {
            Encoding actualEncoding = GetPublicEncoding(codePage);

            for (int b = 0; b <= 0xFF; b++)
            {
                string decoded = actualEncoding.GetString(new[] { (byte)b });
                byte[] reEncoded = actualEncoding.GetBytes(decoded);

                Assert.AreEqual(1, reEncoded.Length, $"codepage {codePage}, byte 0x{b:X2}");
                Assert.AreEqual((byte)b, reEncoded[0], $"codepage {codePage}, byte 0x{b:X2}");
            }
        }

        [TestMethod]
        [DataRow(1252)]
        [DataRow(437)]
        [DataRow(850)]
        public void IsBijective_AllBytesDecodeToDistinctChars(int codePage)
        {
            Encoding actualEncoding = GetPublicEncoding(codePage);
            var seen = new HashSet<char>();
            var collisions = new List<string>();

            for (int b = 0; b <= 0xFF; b++)
            {
                char c = actualEncoding.GetString(new[] { (byte)b })[0];
                if (!seen.Add(c))
                {
                    collisions.Add($"0x{b:X2} -> U+{(int)c:X4}");
                }
            }

            Assert.AreEqual(256, seen.Count, $"codepage {codePage} is not bijective; colliding entries: {string.Join(", ", collisions)}");
        }

        [TestMethod]
        [DataRow(1252)]
        [DataRow(437)]
        [DataRow(850)]
        public void UnmappableChar_EncodesToQuestionMark(int codePage)
        {
            // U+0100 is not present in any of the three shipped tables (verified probe value per
            // 13-RESEARCH.md).
            Encoding actualEncoding = GetPublicEncoding(codePage);
            byte[] bytes = actualEncoding.GetBytes(new[] { (char)0x0100 });

            Assert.AreEqual(1, bytes.Length, $"codepage {codePage}");
            Assert.AreEqual((byte)0x3F, bytes[0], $"codepage {codePage}");
        }

        [TestMethod]
        [DataRow(1252)]
        [DataRow(437)]
        [DataRow(850)]
        public void ZeroLengthInput_IsNotSpecialCased(int codePage)
        {
            Encoding actualEncoding = GetPublicEncoding(codePage);

            Assert.AreEqual(string.Empty, actualEncoding.GetString(new byte[0]), $"codepage {codePage}");
            Assert.AreEqual(0, actualEncoding.GetBytes(string.Empty).Length, $"codepage {codePage}");
        }

        [TestMethod]
        [DataRow(1252)]
        [DataRow(437)]
        [DataRow(850)]
        public void CharCountAndByteCount_AreOneToOne(int codePage)
        {
            Encoding actualEncoding = GetPublicEncoding(codePage);
            char[] chars = "Hello, world!".ToCharArray();
            byte[] bytes = actualEncoding.GetBytes(chars);

            Assert.AreEqual(chars.Length, actualEncoding.GetByteCount(chars, 0, chars.Length), $"codepage {codePage}");
            Assert.AreEqual(bytes.Length, actualEncoding.GetCharCount(bytes, 0, bytes.Length), $"codepage {codePage}");
            Assert.IsTrue(actualEncoding.IsSingleByte, $"codepage {codePage}");
        }

        [TestMethod]
        [DataRow(1252, "windows-1252", "Western European (Windows)")]
        [DataRow(437, "ibm437", "OEM United States")]
        [DataRow(850, "ibm850", "Western European (DOS)")]
        public void ReportsExpectedMetadata(int codePage, string expectedWebName, string expectedEncodingName)
        {
            Encoding actualEncoding = GetPublicEncoding(codePage);

            Assert.IsTrue(actualEncoding.IsSingleByte, $"codepage {codePage}");
            Assert.AreEqual(codePage, actualEncoding.CodePage);
            Assert.AreEqual(expectedWebName, actualEncoding.WebName, $"codepage {codePage}");
            Assert.AreEqual(expectedEncodingName, actualEncoding.EncodingName, $"codepage {codePage}");
        }
    }
}
