using System.Runtime.InteropServices;
using DbfTools.Structs;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// The single most important test in Phase 1. This is the ONLY thing standing between
    /// "DbfFileBuilder is trusted" and "every fixture in this phase is circular" (D-03). Every
    /// other Phase 1 plan leans on the builder being proven here, against the independent
    /// hand-authored KnownGoodBytes oracle -- not against itself and not against the parser.
    /// </summary>
    [TestClass]
    public class DbfFileBuilderTests
    {
        [TestMethod]
        public void DbfFileBuilder_MatchesKnownGoodBytes()
        {
            byte[] actual = new DbfFileBuilder()
                .WithVersion(0x03)
                .WithUpdateDate(0x00, 0x01, 0x01)
                .WithField("ID", 'N', 4, 0)
                .Build();

            CollectionAssert.AreEqual(KnownGoodBytes.MinimalDbf, actual);
        }

        [TestMethod]
        public void DbfFileBuilder_EmitsExactSizedHeaderAndDescriptorSlices()
        {
            // Pitfall 2: Marshal.PtrToStructure reads exactly Marshal.SizeOf bytes with no length
            // check, so an off-by-one silently marshals trailing fields from zeroed padding rather
            // than throwing. This is a cheap early-failure signal, distinct from full byte equality.
            Assert.AreEqual(32, Marshal.SizeOf(typeof(DbfHeader)));
            Assert.AreEqual(32, Marshal.SizeOf(typeof(FieldDescriptor)));

            byte[] actual = new DbfFileBuilder()
                .WithField("ID", 'N', 4, 0)
                .Build();

            // header (32) + one descriptor (32) + terminator (1) + zero records + EOF (1) = 66
            Assert.AreEqual(66, actual.Length);
            Assert.AreEqual(0x0D, actual[32 + 32]);
            Assert.AreEqual(0x1A, actual[actual.Length - 1]);
        }

        [TestMethod]
        public void FlipByte_ReturnsMutatedCloneWithoutModifyingSource()
        {
            byte[] source = KnownGoodBytes.MinimalDbf;
            byte[] originalSnapshot = (byte[])source.Clone();

            byte[] mutated = DbfFileBuilder.FlipByte(source, 0, 0xFF);

            CollectionAssert.AreEqual(originalSnapshot, source);

            int diffCount = 0;
            for (int i = 0; i < source.Length; i++)
            {
                if (source[i] != mutated[i])
                {
                    diffCount++;
                }
            }

            Assert.AreEqual(1, diffCount);
            Assert.AreEqual(0xFF, mutated[0]);
        }
    }
}
