using System.Text;
using DbfTools;
using DbfTools.Encodings;

namespace DbfToolsTests
{
    /// <summary>
    /// Asserts <see cref="LanguageDriverMap.Resolve"/> is a total function over <see cref="byte"/>,
    /// closed over exactly the three shipped <see cref="DbfEncodings"/> instances, and that
    /// <see cref="LanguageDriverMap.ToCodePage"/> carries the full published language-driver table
    /// rather than a convenience subset. ENC-06 and the ENC-03 mapping half are discharged here.
    /// The internal <see cref="LanguageDriverMap"/> type is reachable through the pre-existing
    /// <c>InternalsVisibleTo("DbfToolsTests")</c> friend grant -- no new attribute is required
    /// (D-13-02).
    /// </summary>
    [TestClass]
    public class LanguageDriverMapTests
    {
        [TestMethod]
        public void Resolve_IsTotalOverByte_NeverNullNeverThrows()
        {
            // No exception handling in this method body: any throw from Resolve fails the test with
            // the offending byte value visible in MSTest's own unhandled-exception failure output,
            // which is a stronger signal than a caught-and-reported assertion would be.
            for (int b = 0; b <= 0xFF; b++)
            {
                Encoding actual = LanguageDriverMap.Resolve((byte)b);
                Assert.IsNotNull(actual, $"language driver id 0x{b:X2}");
            }
        }

        [TestMethod]
        public void Resolve_IsClosedOverExactlyTheThreeShippedInstances()
        {
            for (int b = 0; b <= 0xFF; b++)
            {
                Encoding actual = LanguageDriverMap.Resolve((byte)b);
                bool isShipped = ReferenceEquals(actual, DbfEncodings.Cp1252)
                    || ReferenceEquals(actual, DbfEncodings.Cp437)
                    || ReferenceEquals(actual, DbfEncodings.Cp850);

                Assert.IsTrue(isShipped, $"language driver id 0x{b:X2} resolved to an unverified Encoding instance");
            }
        }

        [TestMethod]
        public void Resolve_WellAttestedRows_MatchBothCitedSources()
        {
            // 0x01/0x02/0x03 are the rows both GDAL and MS KB Q129631 agree on exactly.
            Assert.AreSame(DbfEncodings.Cp437, LanguageDriverMap.Resolve(0x01));
            Assert.AreSame(DbfEncodings.Cp850, LanguageDriverMap.Resolve(0x02));
            Assert.AreSame(DbfEncodings.Cp1252, LanguageDriverMap.Resolve(0x03));
        }

        [TestMethod]
        public void Resolve_ShippedIdRows_MatchTheirTable()
        {
            Assert.AreEqual(437, LanguageDriverMap.ToCodePage(0x01));
            Assert.AreEqual(850, LanguageDriverMap.ToCodePage(0x02));
            Assert.AreEqual(1252, LanguageDriverMap.ToCodePage(0x03));
            Assert.AreEqual(1252, LanguageDriverMap.ToCodePage(0x58));
            Assert.AreEqual(1252, LanguageDriverMap.ToCodePage(0x59));

            Assert.AreSame(DbfEncodings.Cp1252, LanguageDriverMap.Resolve(0x58));
            Assert.AreSame(DbfEncodings.Cp1252, LanguageDriverMap.Resolve(0x59));
        }

        [TestMethod]
        public void UnsetLanguageByte_IsNotSpecialCasedAsAnError()
        {
            // The unset language byte 0x00 must resolve through the ordinary cp1252 fallback -- this
            // is what repairs the reported Aloha exports whose language byte is 0.
            Assert.IsNull(LanguageDriverMap.ToCodePage(0x00));
            Assert.AreSame(DbfEncodings.Cp1252, LanguageDriverMap.Resolve(0x00));
        }

        [TestMethod]
        public void UnshippedCodepageIds_RecordTheTruthAndResolverFallsBack()
        {
            // 0x64->852 and 0xC8->1250 name codepages this library does not ship. The map records
            // the truth (ToCodePage returns the real codepage number), while the resolver still
            // falls back to cp1252 rather than returning null, throwing, or performing a runtime
            // codepage lookup.
            Assert.AreEqual(852, LanguageDriverMap.ToCodePage(0x64));
            Assert.AreEqual(1250, LanguageDriverMap.ToCodePage(0xC8));

            Assert.AreSame(DbfEncodings.Cp1252, LanguageDriverMap.Resolve(0x64));
            Assert.AreSame(DbfEncodings.Cp1252, LanguageDriverMap.Resolve(0xC8));
        }

        [TestMethod]
        public void DeliberatelyUnmappedId_0x57_HasAnExecutableAssertion()
        {
            // LDID 0x57 is recorded as deliberately unmapped (D-13-13), not as an explicit
            // 0x57->1252 table row -- see LanguageDriverMap's type remarks for why. It still falls
            // through the ordinary cp1252 fallback at runtime.
            Assert.IsNull(LanguageDriverMap.ToCodePage(0x57));
            Assert.AreSame(DbfEncodings.Cp1252, LanguageDriverMap.Resolve(0x57));
        }

        [TestMethod]
        public void HighEndOfRange_0xFF_FallsBackToCp1252()
        {
            Assert.AreSame(DbfEncodings.Cp1252, LanguageDriverMap.Resolve(0xFF));
        }

        [TestMethod]
        public void ToCodePage_TableIsTheFullPublishedTable_NotAConvenienceSubset()
        {
            int mappedCount = 0;
            for (int b = 0; b <= 0xFF; b++)
            {
                if (LanguageDriverMap.ToCodePage((byte)b) != null)
                {
                    mappedCount++;
                }
            }

            // Floor, not an exact-count equality: a later milestone adding a row to the published
            // table should not redden this test. The point is catching a map that was quietly
            // narrowed, not freezing today's exact row count.
            Assert.IsTrue(mappedCount >= 60, $"expected at least 60 mapped language driver IDs, found {mappedCount}");
        }
    }
}
