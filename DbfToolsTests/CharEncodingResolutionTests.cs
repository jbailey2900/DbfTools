using System.Text;
using DbfTools;
using DbfTools.Encodings;
using DbfTools.Structs;

namespace DbfToolsTests
{
    /// <summary>
    /// Direct precedence proof over <see cref="DbfReader.ResolveCharEncoding"/> (D-14-02 part 1):
    /// asserts ENC-02's order -- caller wins, then the header language byte, then cp1252 -- by
    /// REFERENCE EQUALITY against the <see cref="DbfEncodings"/> statics, exactly the style
    /// <see cref="LanguageDriverMapTests"/> already uses. A precedence bug is reported here as a
    /// precedence bug, not three layers away as a character mismatch (that end-to-end proof lives in
    /// <see cref="CharEncodingReaderTests"/> instead).
    /// </summary>
    [TestClass]
    public class CharEncodingResolutionTests
    {
        [TestMethod]
        public void CallerEncoding_WinsOverASetHeaderByte()
        {
            // header.language = 0x01 resolves to cp437 when no caller is supplied (Task's rung 2) --
            // deliberately paired with an explicit cp1252 caller so this test also proves "override
            // took effect", not merely "override wasn't ignored": cp437 and cp1252 genuinely disagree
            // at byte 0x91, unlike cp437-vs-cp850 which agree there.
            var header = new DbfHeader { language = 0x01 };

            Encoding resolved = DbfReader.ResolveCharEncoding(DbfEncodings.Cp1252, header);

            Assert.AreSame(DbfEncodings.Cp1252, resolved);
        }

        [TestMethod]
        public void HeaderByte_WinsWhenCallerExpressedNoPreference()
        {
            var header = new DbfHeader { language = 0x01 };

            Encoding resolved = DbfReader.ResolveCharEncoding(null, header);

            Assert.AreSame(DbfEncodings.Cp437, resolved);
        }

        [TestMethod]
        public void Cp1252Fallback_WhenNeitherCallerNorMappedHeaderByteIsPresent()
        {
            // Unset (0x00) is the fallback rung.
            var unsetHeader = new DbfHeader { language = 0x00 };
            Assert.AreSame(DbfEncodings.Cp1252, DbfReader.ResolveCharEncoding(null, unsetHeader));

            // An id naming a codepage this library does not ship (0x64 -> 852) also falls back --
            // "unmapped" and "unset" are both covered by this rung, not only the unset one.
            var unshippedHeader = new DbfHeader { language = 0x64 };
            Assert.AreSame(DbfEncodings.Cp1252, DbfReader.ResolveCharEncoding(null, unshippedHeader));
        }

        [TestMethod]
        public void ResolveCharEncoding_IsTotalOverHeaderByte_WithNullCaller_NeverNullNeverThrows()
        {
            // No exception handling in this method body, matching
            // LanguageDriverMapTests.Resolve_IsTotalOverByte_NeverNullNeverThrows: an unhandled throw
            // with the offending byte visible in MSTest's own failure output is a stronger signal than
            // a caught assertion.
            for (int b = 0; b <= 0xFF; b++)
            {
                var header = new DbfHeader { language = (byte)b };

                Encoding actual = DbfReader.ResolveCharEncoding(null, header);

                Assert.IsNotNull(actual, $"language driver id 0x{b:X2}");

                bool isShipped = ReferenceEquals(actual, DbfEncodings.Cp1252)
                    || ReferenceEquals(actual, DbfEncodings.Cp437)
                    || ReferenceEquals(actual, DbfEncodings.Cp850);

                Assert.IsTrue(isShipped, $"language driver id 0x{b:X2} resolved to an unverified Encoding instance");
            }
        }
    }
}
