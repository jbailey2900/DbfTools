using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// ROADMAP success criterion #2 made executable: "Deliberately corrupting one byte of the record
    /// stride in a fixture causes a test to FAIL." This file proves the parser is NOT offset-blind by
    /// flipping exactly one byte in a known-good, heterogeneous, non-sentinel fixture (D-04) and
    /// asserting the parsed output diverges. It asserts DIVERGENCE ONLY -- it never pins the exact
    /// garbage value a corrupted parse produces, because pinning that would couple the test to
    /// incidental byte layout rather than to the property actually being guaranteed.
    ///
    /// The fixture POCO here is file-local and intentionally distinct from FieldTypeTests.cs's POCO
    /// (same builder, different shape) to avoid a cross-file conflict within the same execution wave.
    ///
    /// Known, accepted future churn: Phase 2 adds bounds checks and DbfFormatException, at which point
    /// a corrupted fixture will THROW rather than return misaligned data, and these tests will be
    /// rewritten to expect the throw. That is anticipated, scoped work, not test brittleness.
    /// </summary>
    [TestClass]
    public class OffsetSensitivityTests
    {
        private const int HeaderSize = 32;
        private const int DescriptorSize = 32;

        // CODE is the first field descriptor, immediately after the 32-byte header. Within a 32-byte
        // field descriptor, fieldLen sits at byte offset 16 (11-byte fieldName + 1-byte fieldType +
        // 4-byte address = 16 preceding bytes). See DbfTools/Structs/FieldDescriptor.cs.
        private const int CodeFieldLenByteOffset = HeaderSize + 16;

        // Header bytes 10-11 hold recordLen (Int16 LE) -- see DbfTools/Structs/DbfHeader.cs. Byte 10
        // is the low byte, sufficient to corrupt for an 18-byte recordLen (fits in one byte).
        private const int HeaderRecordLenLowByteOffset = 10;

        /// <summary>File-local fixture POCO -- distinct from FieldTypeTests.FieldTypeRecord (D-04).</summary>
        internal class OffsetFixtureRecord
        {
            public int Code { get; set; }
            public string Name { get; set; } = string.Empty;
            public bool Active { get; set; }
        }

        /// <summary>
        /// Builds a fresh 3-record, 3-field (N/C/L) heterogeneous, non-sentinel fixture. Field
        /// lengths deliberately differ (CODE=6, NAME=10) so a 1-byte shift lands inside visible
        /// content rather than padding.
        /// </summary>
        private static byte[] BuildKnownGoodBytes()
        {
            return new DbfFileBuilder()
                .WithField("CODE", 'N', 6, 0)
                .WithField("NAME", 'C', 10)
                .WithField("ACTIVE", 'L', 1)
                .WithRecord(false, 100234, "AlphaFirst", true)
                .WithRecord(false, 200567, "BetaSecond", false)
                .WithRecord(false, 300891, "GammaThird", true)
                .Build();
        }

        [TestMethod]
        public void FlippingRecordStrideByte_ShiftsSubsequentRecordsAndChangesParsedOutput()
        {
            byte[] goodBytes = BuildKnownGoodBytes();
            string goodPath = DbfFileBuilder.WriteToTempFile(goodBytes);
            string? corruptedPath = null;

            try
            {
                List<OffsetFixtureRecord> goodRecords = DbfReader.ReadDbf<OffsetFixtureRecord>(goodPath);
                Assert.AreEqual(3, goodRecords.Count, "Sanity check: the uncorrupted fixture must parse cleanly before we corrupt it.");

                // Increment recordLen by one. Every ReadBytes(header.recordLen) call in the record
                // loop now consumes one extra byte per iteration, progressively shifting every record
                // after the first off its true byte boundary -- ROADMAP SC-2's "record stride" case.
                byte originalRecordLenLowByte = goodBytes[HeaderRecordLenLowByteOffset];
                byte[] corruptedBytes = DbfFileBuilder.FlipByte(
                    goodBytes, HeaderRecordLenLowByteOffset, (byte)(originalRecordLenLowByte + 1));
                corruptedPath = DbfFileBuilder.WriteToTempFile(corruptedBytes);

                List<OffsetFixtureRecord> corruptedRecords = DbfReader.ReadDbf<OffsetFixtureRecord>(corruptedPath);

                Assert.IsTrue(
                    corruptedRecords.Count >= 2,
                    "Expected at least 2 records to remain parseable after the stride corruption so record[1] can be compared.");

                // Record[0] is unaffected (it starts right after the header regardless of recordLen),
                // but record[1]'s read cursor has already drifted by one byte -- its NAME field must
                // no longer match the known-good value.
                Assert.AreNotEqual(
                    goodRecords[1].Name,
                    corruptedRecords[1].Name,
                    "Corrupting the record stride byte did not change parsed output -- the harness cannot detect record misalignment.");
            }
            finally
            {
                File.Delete(goodPath);
                if (corruptedPath != null)
                {
                    File.Delete(corruptedPath);
                }
            }
        }

        [TestMethod]
        public void FlippingFieldLengthDescriptorByte_ShiftsAdjacentFieldAndChangesParsedOutput()
        {
            byte[] goodBytes = BuildKnownGoodBytes();
            string goodPath = DbfFileBuilder.WriteToTempFile(goodBytes);
            string? corruptedPath = null;

            try
            {
                List<OffsetFixtureRecord> goodRecords = DbfReader.ReadDbf<OffsetFixtureRecord>(goodPath);
                Assert.AreEqual(3, goodRecords.Count, "Sanity check: the uncorrupted fixture must parse cleanly before we corrupt it.");

                // Decrement CODE's fieldLen descriptor byte from 6 to 5. header.recordLen is untouched
                // (still the true 18), so the record buffer itself is read at the correct length --
                // but within that buffer, the reader now consumes only 5 bytes for CODE instead of 6,
                // so the ADJACENT field (NAME) is read starting one byte early: the record's CONTENT
                // offset case (ROADMAP SC-2), distinct from the record-stride case above.
                byte originalCodeFieldLen = goodBytes[CodeFieldLenByteOffset];
                Assert.AreEqual((byte)6, originalCodeFieldLen, "Fixture assumption changed -- update CodeFieldLenByteOffset/expected length together.");

                byte[] corruptedBytes = DbfFileBuilder.FlipByte(
                    goodBytes, CodeFieldLenByteOffset, (byte)(originalCodeFieldLen - 1));
                corruptedPath = DbfFileBuilder.WriteToTempFile(corruptedBytes);

                List<OffsetFixtureRecord> corruptedRecords = DbfReader.ReadDbf<OffsetFixtureRecord>(corruptedPath);

                Assert.IsTrue(
                    corruptedRecords.Count >= 1,
                    "Expected at least 1 record to remain parseable after the field-length corruption so record[0] can be compared.");

                Assert.AreNotEqual(
                    goodRecords[0].Name,
                    corruptedRecords[0].Name,
                    "Corrupting the CODE field's length descriptor byte did not shift NAME's parsed value -- the harness cannot detect content-offset misalignment.");
            }
            finally
            {
                File.Delete(goodPath);
                if (corruptedPath != null)
                {
                    File.Delete(corruptedPath);
                }
            }
        }
    }
}
