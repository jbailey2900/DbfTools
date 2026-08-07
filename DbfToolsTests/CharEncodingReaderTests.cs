using System.Data;
using System.Text;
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

        /// <summary>File-local fixture POCO for the ENC-07 printable-ASCII generic-path case.</summary>
        internal class AsciiRecord
        {
            public string TEXT { get; set; } = string.Empty;
        }

        /// <summary>File-local fixture POCO for the ENC-07/ENC-10 known-good realistic-value case.</summary>
        internal class NameOnlyRecord
        {
            public string NAME { get; set; } = string.Empty;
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

        [TestMethod]
        public void PureAsciiContent_FullRangeThroughReadDataTable_IsByteIdenticalToEncodingAscii()
        {
            // ENC-07: this is D-ENC-02's "bug fix, not breaking change" claim made testable rather than
            // asserted. Every byte 0x00-0x7F, in order, through a width-128 'C' field (so PadRightBytes
            // adds no padding and the DataTable path's lack of trimming lets the control-character
            // edges through the assertion too).
            byte[] asciiRange = new byte[128];
            for (int i = 0; i < asciiRange.Length; i++)
            {
                asciiRange[i] = (byte)i;
            }

            string path = new DbfFileBuilder()
                .WithField("ASCIIALL", 'C', 128)
                .WithRecord(false, asciiRange)
                .BuildToTempFile();

            try
            {
                DataTable table = DbfReader.ReadDataTable(path);

                Assert.AreEqual(1, table.Rows.Count);
                Assert.AreEqual(Encoding.ASCII.GetString(asciiRange), table.Rows[0]["ASCIIALL"]);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void PrintableAsciiContent_ThroughReadDbfGeneric_MatchesEncodingAsciiWithTrimAsNoOp()
        {
            // ENC-07, generic-path companion: bytes 0x21-0x7E contain no whitespace anywhere, so
            // .Trim() cannot mask a difference at either edge -- the trimming reader is covered by the
            // same identity claim as the non-trimming one above.
            var printableAscii = new byte[0x7E - 0x21 + 1];
            for (int i = 0; i < printableAscii.Length; i++)
            {
                printableAscii[i] = (byte)(0x21 + i);
            }

            string path = new DbfFileBuilder()
                .WithField("TEXT", 'C', (byte)printableAscii.Length)
                .WithRecord(false, printableAscii)
                .BuildToTempFile();

            try
            {
                List<AsciiRecord> records = DbfReader.ReadDbf<AsciiRecord>(path);

                Assert.AreEqual(1, records.Count);
                Assert.AreEqual(Encoding.ASCII.GetString(printableAscii), records[0].TEXT);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void LanguageByteSet_ReadThroughOneArgumentOverload_DecodesViaCp437FromHeaderByte()
        {
            // ENC-03 (reader-wiring half): the header language byte 0x01 maps to cp437 (D-13-13's
            // cited LDID table). Byte 0x91 decodes to U+00E6 ('ae') under cp437 -- this is the first
            // fixture in the phase to exercise WithLanguage, so it also proves the builder writes
            // header byte 29 and the reader actually reads it.
            string path = new DbfFileBuilder()
                .WithLanguage(0x01)
                .WithField("LONGNAME", 'C', 25)
                .WithRecord(false, new byte[] { 0x41, 0x91, 0x42 })
                .BuildToTempFile();

            try
            {
                List<CharRecord> records = DbfReader.ReadDbf<CharRecord>(path);

                Assert.AreEqual(1, records.Count);
                Assert.AreEqual("A\u00E6B", records[0].LONGNAME);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void CallerEncoding_OverridesHeaderByteOnBothReaders_ProvenByThreeWayContrast()
        {
            // ENC-02, API-01, API-02: ONE fixture, read three ways. cp437-vs-cp1252 is the load-bearing
            // pairing -- both disagree at byte 0x91 (U+00E6 vs U+2018), unlike cp437-vs-cp850 which
            // agree there and would let a broken override pass by coincidence.
            string path = new DbfFileBuilder()
                .WithLanguage(0x01)
                .WithField("LONGNAME", 'C', 25)
                .WithRecord(false, new byte[] { 0x41, 0x91, 0x42 })
                .BuildToTempFile();

            try
            {
                // 1. One-argument overload: header byte 0x01 -> cp437.
                List<CharRecord> viaHeader = DbfReader.ReadDbf<CharRecord>(path);
                Assert.AreEqual("A\u00E6B", viaHeader[0].LONGNAME);

                // 2. Caller-supplied cp1252 overrides the header byte.
                List<CharRecord> viaCallerGeneric = DbfReader.ReadDbf<CharRecord>(path, DbfEncodings.Cp1252);
                Assert.AreEqual("A\u2018B", viaCallerGeneric[0].LONGNAME);

                // 3. Same override through the DataTable path, untrimmed (ENC-10): 3 content chars +
                // 22 trailing spaces to fill the declared 25-char width.
                DataTable viaCallerDataTable = DbfReader.ReadDataTable(path, DbfEncodings.Cp1252);
                string expected = "A\u2018B" + new string(' ', 22);
                Assert.AreEqual(25, expected.Length);
                Assert.AreEqual(expected, viaCallerDataTable.Rows[0]["LONGNAME"]);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void NullEncoding_OnGenericOverload_ThrowsArgumentNullExceptionNamingEncodingParameter()
        {
            // D-14-03: ThrowsExactly (not Throws) pins "native and unwrapped, never a
            // DbfFormatException" -- it fails if a derived exception type is thrown instead.
            string path = new DbfFileBuilder()
                .WithField("LONGNAME", 'C', 25)
                .WithRecord(false, "irrelevant")
                .BuildToTempFile();

            try
            {
                ArgumentNullException ex = Assert.ThrowsExactly<ArgumentNullException>(
                    () => DbfReader.ReadDbf<CharRecord>(path, null!));

                Assert.AreEqual("encoding", ex.ParamName);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void NullEncoding_OnDataTableOverload_ThrowsArgumentNullExceptionNamingEncodingParameter()
        {
            string path = new DbfFileBuilder()
                .WithField("LONGNAME", 'C', 25)
                .WithRecord(false, "irrelevant")
                .BuildToTempFile();

            try
            {
                ArgumentNullException ex = Assert.ThrowsExactly<ArgumentNullException>(
                    () => DbfReader.ReadDataTable(path, null!));

                Assert.AreEqual("encoding", ex.ParamName);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void NullEncoding_WithNonExistentPath_ThrowsArgumentNullExceptionNotFileNotFoundException()
        {
            // D-14-04: the guard must beat the I/O. A GUID-based path that is deliberately never
            // created, combined with a null encoding, must surface ArgumentNullException -- the only
            // assertion that actually distinguishes "argument validation runs first" from "argument
            // validation runs somewhere".
            string missingPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}-missing.dbf");
            Assert.IsFalse(File.Exists(missingPath));

            Assert.ThrowsExactly<ArgumentNullException>(
                () => DbfReader.ReadDbf<CharRecord>(missingPath, null!));
            Assert.ThrowsExactly<ArgumentNullException>(
                () => DbfReader.ReadDataTable(missingPath, null!));
        }

        [TestMethod]
        public void KnownGoodAsciiValue_AnchorBayTrading_ReadsUnpaddedThroughGenericAndPaddedThroughDataTable()
        {
            // The human-legible companion to the two exhaustive range tests above: the exact ASCII
            // string PackSmoke/Program.cs already asserts against elsewhere in this repo (ENC-07,
            // ENC-10).
            string path = new DbfFileBuilder()
                .WithField("NAME", 'C', 25)
                .WithRecord(false, "Anchor Bay Trading")
                .BuildToTempFile();

            try
            {
                List<NameOnlyRecord> generic = DbfReader.ReadDbf<NameOnlyRecord>(path);
                Assert.AreEqual(1, generic.Count);
                Assert.AreEqual("Anchor Bay Trading", generic[0].NAME);

                DataTable dataTable = DbfReader.ReadDataTable(path);
                Assert.AreEqual(1, dataTable.Rows.Count);
                Assert.AreEqual("Anchor Bay Trading".PadRight(25), dataTable.Rows[0]["NAME"]);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void Cp1252Fallback_TrailingNoBreakSpaceByte_SurvivesPaddingRemovalInReadDbfGeneric()
        {
            // Regression guard for 14-REVIEW.md WR-01. cp1252 0xA0 decodes to U+00A0 (NO-BREAK
            // SPACE), which Char.IsWhiteSpace -- and therefore String.Trim() -- treats as trimmable.
            // Placing that byte LAST in the content (not interior, as the tracer tests deliberately
            // do) is what distinguishes padding removal from content destruction: 'A' 0xA0 followed
            // by 21 bytes of 0x20 padding must yield "A\u00A0", never "A".
            //
            // This was unreachable before codepage decoding landed -- Encoding.ASCII mapped 0xA0 to
            // '?', which is not whitespace and so survived Trim() intact.
            string path = new DbfFileBuilder()
                .WithField("LONGNAME", 'C', 25)
                .WithRecord(false, new byte[] { 0x41, 0xA0 })
                .BuildToTempFile();

            try
            {
                List<CharRecord> records = DbfReader.ReadDbf<CharRecord>(path);

                Assert.AreEqual(1, records.Count);
                Assert.AreEqual("A\u00A0", records[0].LONGNAME);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void Cp437_TrailingByteDecodingToNoBreakSpace_SurvivesPaddingRemovalInReadDbfGeneric()
        {
            // Same defect class as above via the header-language-byte path rather than the fallback:
            // LDID 0x01 selects cp437, whose 0xFF entry is also U+00A0. Proves the fix is a property
            // of the trimming rule itself, not of one codepage table.
            string path = new DbfFileBuilder()
                .WithLanguage(0x01)
                .WithField("LONGNAME", 'C', 25)
                .WithRecord(false, new byte[] { 0x41, 0xFF })
                .BuildToTempFile();

            try
            {
                List<CharRecord> records = DbfReader.ReadDbf<CharRecord>(path);

                Assert.AreEqual(1, records.Count);
                Assert.AreEqual("A\u00A0", records[0].LONGNAME);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void PaddingRemoval_StripsAsciiSpaceFromBothEndsButLeavesNonBreakingSpace()
        {
            // Pins the exact semantics Trim(' ') gives the 'C' arm, so a future change back to the
            // no-argument Trim() fails loudly here rather than silently eating data.
            //
            // The fix deliberately narrowed only the CHARACTER SET (Unicode whitespace -> ASCII
            // 0x20), not which ends are trimmed: leading ASCII spaces are still stripped, exactly as
            // before this phase. 0x20 0x41 0xA0 therefore yields "A" + U+00A0 -- leading pad gone,
            // trailing no-break space kept.
            string path = new DbfFileBuilder()
                .WithField("LONGNAME", 'C', 25)
                .WithRecord(false, new byte[] { 0x20, 0x41, 0xA0 })
                .BuildToTempFile();

            try
            {
                List<CharRecord> records = DbfReader.ReadDbf<CharRecord>(path);

                Assert.AreEqual(1, records.Count);
                Assert.AreEqual("A\u00A0", records[0].LONGNAME);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void AsciiControlWhitespaceAtBothEdges_SurvivesPaddingRemovalInReadDbfGeneric()
        {
            // ENC-07 seam-closure characterization guard, NOT a bug reproduction. It pins CURRENT
            // (1.1.0) behaviour as correct:
            //
            // (1) The no-argument Trim() removes every character Char.IsWhiteSpace accepts, which
            //     over 0x00-0x7F is exactly 0x09-0x0D (TAB, LF, VT, FF, CR) plus 0x20 (ASCII space).
            // (2) The argument-taking Trim(' ') used by the 'C' arm removes 0x20 alone.
            // (3) Those two facts together mean this is the ONLY pure-ASCII behaviour difference
            //     between 1.0.0 and 1.1.0 -- and it is exactly the seam the two existing ENC-07 tests
            //     fall either side of: PureAsciiContent_FullRangeThroughReadDataTable_... sweeps all
            //     of 0x00-0x7F but through the non-trimming ReadDataTable, while
            //     PrintableAsciiContent_ThroughReadDbfGeneric_... goes through the trimming reader but
            //     is capped at 0x21-0x7E, a range chosen precisely because it contains no whitespace.
            //     Neither test can see a control byte survive at the edge of a trimmed value.
            //
            // Each case places the SAME control byte at both edges of the content, bracketing a
            // literal 'A', preceded by one leading ASCII space (padding). On disk that is:
            //   0x20 <control> 0x41 <control>, then 21 bytes of 0x20 padding from PadRightBytes.
            // The leading 0x20 must still be stripped (ASCII space padding removal is unaffected);
            // the two control bytes, being content, must not be.
            //
            // Expected values are built as three concatenated string literals -- the control
            // character's four-hex-digit Unicode escape, then "A", then the same escape again --
            // rather than a single fused literal, so the letter 'A' is never ambiguously adjacent to
            // a bare four-hex-digit escape. This repo has a standing hazard (D-13-07) where a tool
            // emitted literal control BYTES where escape TEXT was intended; escapes only, never
            // pasted or typed control characters, anywhere in this file.
            var cases = new (byte ControlByte, string Expected, string HexLabel)[]
            {
                (0x09, "\u0009" + "A" + "\u0009", "0x09"),
                (0x0A, "\u000A" + "A" + "\u000A", "0x0A"),
                (0x0B, "\u000B" + "A" + "\u000B", "0x0B"),
                (0x0C, "\u000C" + "A" + "\u000C", "0x0C"),
                (0x0D, "\u000D" + "A" + "\u000D", "0x0D"),
            };

            foreach (var testCase in cases)
            {
                string path = new DbfFileBuilder()
                    .WithField("LONGNAME", 'C', 25)
                    .WithRecord(false, new byte[] { 0x20, testCase.ControlByte, 0x41, testCase.ControlByte })
                    .BuildToTempFile();

                try
                {
                    List<CharRecord> records = DbfReader.ReadDbf<CharRecord>(path);

                    Assert.AreEqual(1, records.Count, $"case {testCase.HexLabel}: expected exactly one record");
                    Assert.AreEqual(testCase.Expected, records[0].LONGNAME, $"case {testCase.HexLabel}: control byte was not preserved intact at both edges");
                    Assert.AreEqual(3, records[0].LONGNAME.Length, $"case {testCase.HexLabel}: ASCII space padding was not fully stripped from both ends");
                }
                finally
                {
                    File.Delete(path);
                }
            }
        }
    }
}
