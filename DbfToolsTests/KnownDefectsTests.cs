using System.Data;
using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// Standing home for every current-behavior defect the characterization harness surfaces (D-02).
    ///
    /// Originally, every test in this class pinned the parser's CURRENT, WRONG behavior and passed
    /// against the unfixed code -- on purpose (D-01, D-05 step 2). These were Feathers-style
    /// characterization tests, existing so plan 08 could fix Defect A and Defect B with a net under
    /// them.
    ///
    /// Plan 08 has now landed both fixes. Defect A's and Defect B's tests below were rewritten (same
    /// fixture bytes, corrected expectations) to assert the CORRECT behavior -- they remain in this
    /// file and keep the KnownDefects category as their permanent home and regression guard against
    /// either defect being reintroduced. Pins 3 and 4 are NOT fixed by plan 08 (deferred to Phase 2)
    /// and remain unmodified, still pinning current-wrong behavior.
    /// </summary>
    [TestClass]
    public class KnownDefectsTests
    {
        /// <summary>File-local fixture POCO for Defect A (the 'T' zero-byte read).</summary>
        internal class DefectA_TimestampRecord
        {
            public DateTime Tstamp { get; set; }
            public string Code { get; set; } = string.Empty;
            public long Qty { get; set; }
        }

        /// <summary>File-local fixture POCO for Defect B (unmapped-column cursor desync). Deliberately
        /// omits a property for the fixtures' middle "ORPHAN" column.</summary>
        internal class DefectB_UnmappedColumnRecord
        {
            public string Alpha { get; set; } = string.Empty;
            public string Omega { get; set; } = string.Empty;
        }

        /// <summary>File-local fixture POCO for Pin 4 (mapped property, unsupported 'M' type byte).</summary>
        internal class Pin4_UnsupportedTypeRecord
        {
            public string Before { get; set; } = string.Empty;
            public string Memofield { get; set; } = string.Empty;
            public string After { get; set; } = string.Empty;
        }

        private static readonly DateTime DefectATimestampValue = new DateTime(2023, 5, 10, 14, 30, 0);

        private static string? _defectAPath;
        private static string? _defectBEqualLenPath;
        private static string? _defectBDiffLenPath;
        private static string? _pin3Path;
        private static string? _pin4Path;

        [ClassInitialize]
        public static void ClassInitialize(TestContext _)
        {
            // ----- Defect A: 'T' has no case in DbfReader.cs's switch (lines 80-190), so it consumes
            // ZERO bytes. CODE (the field immediately after TSTAMP) then reads TSTAMP's own raw bytes
            // instead of its written value "WXYZ". QTY is included as a third field per the plan's
            // "at least one more field" instruction, purely to show the misalignment cascades further;
            // its exact misaligned value is not asserted (only CODE's is, per the plan's precise-pin
            // instruction).
            _defectAPath = new DbfFileBuilder()
                .WithField("TSTAMP", 'T', 8)
                .WithField("CODE", 'C', 4)
                .WithField("QTY", 'N', 5, 0)
                .WithRecord(false, DefectATimestampValue, "WXYZ", 12345)
                .BuildToTempFile();

            // ----- Defect B, case 1 (equal-length unmapped column): ORPHAN and OMEGA are both 6 bytes.
            // The POCO declares no "Orphan" property, so DbfReader.cs:70-76's `continue` skips reading
            // ORPHAN's 6 bytes entirely, leaving the cursor pointed at ORPHAN's actual bytes when
            // OMEGA's read begins. OMEGA therefore reads ORPHAN's value, not its own.
            _defectBEqualLenPath = new DbfFileBuilder()
                .WithField("ALPHA", 'C', 6)
                .WithField("ORPHAN", 'C', 6)
                .WithField("OMEGA", 'C', 6)
                .WithRecord(false, "AAAAAA", "OOOOOO", "WWWWWW")
                .BuildToTempFile();

            // ----- Defect B, case 2 (different-length unmapped column): ORPHAN is now only 3 bytes
            // while OMEGA is still 6. The cursor is left exactly 3 bytes short (not 6), so OMEGA reads
            // ORPHAN's 3 bytes ("OOO") followed by the first 3 bytes of its OWN actual value ("WWW").
            // This proves the desync magnitude tracks the skipped column's fieldLen, not something
            // incidental.
            _defectBDiffLenPath = new DbfFileBuilder()
                .WithField("ALPHA", 'C', 6)
                .WithField("ORPHAN", 'C', 3)
                .WithField("OMEGA", 'C', 6)
                .WithRecord(false, "AAAAAA", "OOO", "WWWWWW")
                .BuildToTempFile();

            // ----- Pin 3: DtDbfReader.cs's 'N' column-type inference (lines 56-58) samples only the
            // first record's raw bytes. FIRST is a normal 'C' field so `col` is a real, already-added
            // DataColumn by the time BADNUM is processed. BADNUM has count==0 but its first record's
            // raw text contains a '.' ("1.23" via a raw string value, bypassing the numeric formatter),
            // so NEITHER inference `if` fires -- `col` still holds FIRST's DataColumn, and
            // dt.Columns.Add(col) (line 81) attempts to add that already-table-owned instance again.
            _pin3Path = new DbfFileBuilder()
                .WithField("FIRST", 'C', 4)
                .WithField("BADNUM", 'N', 5, 0)
                .WithRecord(false, "ABCD", "1.23")
                .BuildToTempFile();

            // ----- Pin 4: MEMOFIELD is built as a normal 'C' field (so its 10 bytes are deterministic
            // ASCII), then its FIELD DESCRIPTOR's type byte is patched from 'C' (0x43) to 'M' (0x4D)
            // after Build() -- the same post-Build byte-patch technique EdgeCaseTests uses for its
            // invalid-date fixture. Byte offset: header (32) + BEFORE's descriptor (32) + 11 (offset of
            // the type byte within a 32-byte FieldDescriptor) = 75.
            byte[] pin4Bytes = new DbfFileBuilder()
                .WithField("BEFORE", 'C', 4)
                .WithField("MEMOFIELD", 'C', 10)
                .WithField("AFTER", 'C', 4)
                .WithRecord(false, "PRE1", "1234567890", "POST")
                .Build();
            pin4Bytes = DbfFileBuilder.FlipByte(pin4Bytes, 75, (byte)'M');
            _pin4Path = DbfFileBuilder.WriteToTempFile(pin4Bytes);
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            foreach (string? path in new[] { _defectAPath, _defectBEqualLenPath, _defectBDiffLenPath, _pin3Path, _pin4Path })
            {
                if (path != null && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }

        // ================================================================================
        // Defect A: FIXED by plan 08 -- DbfReader.cs's switch gained a case 'T' (mirroring
        // DtDbfReader.cs:145-152) that reads exactly 8 bytes and calls the shared julianToDateTime
        // helper. The test below now asserts the CORRECT behavior and is the permanent regression
        // guard against this defect being reintroduced (same fixture bytes as before the fix --
        // only the expectation changed).
        // ================================================================================

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void DefectA_Fixed_TimestampFieldParsesCorrectly_CodeFieldNoLongerMisaligned()
        {
            List<DefectA_TimestampRecord> records = DbfReader.ReadDbf<DefectA_TimestampRecord>(_defectAPath!);

            Assert.AreEqual(1, records.Count);

            // TSTAMP now parses to the exact DateTime (date AND time-of-day) written into the fixture.
            Assert.AreEqual(DefectATimestampValue, records[0].Tstamp);

            // CODE -- the field immediately after TSTAMP -- now reads ITS OWN written value "WXYZ"
            // instead of TSTAMP's raw bytes. This is what proves the fix consumes exactly 8 bytes,
            // not zero.
            Assert.AreEqual("WXYZ", records[0].Code);

            // The two reader paths now AGREE on the same fixture bytes -- the divergence plan 07
            // documented between ReadDbf<T>() and the DataTable path is closed.
            DataTable table = DbfReader.ReadDbf(_defectAPath!);
            Assert.AreEqual(records[0].Tstamp, (DateTime)table.Rows[0]["TSTAMP"]);
        }

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void DefectA_DataTablePath_ProducesCorrectTimestampAndSubsequentField()
        {
            // Contrast: DtDbfReader.cs:145-152 already handles 'T' correctly. The SAME fixture bytes,
            // read via the DataTable path, produce the CORRECT timestamp and the CORRECT subsequent
            // field -- proving the two readers genuinely diverge on Defect A.
            DataTable table = DbfReader.ReadDbf(_defectAPath!);

            Assert.AreEqual(1, table.Rows.Count);
            Assert.AreEqual(DefectATimestampValue, table.Rows[0]["TSTAMP"]);
            Assert.AreEqual("WXYZ", table.Rows[0]["CODE"]);
            Assert.AreEqual(12345L, table.Rows[0]["QTY"]);
        }

        // ================================================================================
        // Defect B: FIXED by plan 08 -- the unmapped-column guard in DbfReader.cs now reads and
        // discards field.fieldLen bytes before its `continue`, so the record cursor stays aligned.
        // The tests below now assert the CORRECT behavior and are the permanent regression guard
        // against this defect being reintroduced (same fixture bytes as before the fix -- only the
        // expectation changed).
        //
        // CONSUMER-VISIBLE BEHAVIOR CHANGE (for Phase 7 / DOCS-02): fixing Defect B changes what
        // ReadDbf<T>() returns for any real Aloha table containing a column Crossbow's model class
        // does not declare. Crossbow was silently reading MISALIGNED GARBAGE in that case before
        // this fix. The fix is strictly correct, but it is a live behavior change, not a no-op.
        // ================================================================================

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void DefectB_Fixed_UnmappedColumn_NoLongerDesyncsCursor_EqualLengthOrphanAndOmega()
        {
            List<DefectB_UnmappedColumnRecord> records =
                DbfReader.ReadDbf<DefectB_UnmappedColumnRecord>(_defectBEqualLenPath!);

            Assert.AreEqual(1, records.Count);

            // ALPHA precedes the unmapped ORPHAN column, so it reads correctly (unchanged by the fix).
            Assert.AreEqual("AAAAAA", records[0].Alpha);

            // OMEGA now reads its OWN written value "WWWWWW" instead of ORPHAN's -- proving the
            // cursor advanced past the unmapped column's full 6 bytes.
            Assert.AreEqual("WWWWWW", records[0].Omega);
        }

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void DefectB_Fixed_UnmappedColumn_NoLongerDesyncsCursor_DifferentLength_MagnitudeTracksFieldLen()
        {
            List<DefectB_UnmappedColumnRecord> records =
                DbfReader.ReadDbf<DefectB_UnmappedColumnRecord>(_defectBDiffLenPath!);

            Assert.AreEqual(1, records.Count);
            Assert.AreEqual("AAAAAA", records[0].Alpha);

            // ORPHAN is now only 3 bytes (was 6 in the equal-length fixture above). OMEGA still
            // reads its OWN correct 6-byte value "WWWWWW" -- proving the fix consumes EXACTLY
            // field.fieldLen bytes for the unmapped column, not a hardcoded amount.
            Assert.AreEqual("WWWWWW", records[0].Omega);
        }

        // ================================================================================
        // Pin 3 (harness discovery): DtDbfReader's non-exhaustive 'N' type inference is a latent
        // CRASH, not a style issue. Deferred to Phase 2 (API-03 DbfFormatException, API-04 bounds
        // checks) -- accepted here per the threat model, NOT fixed in this phase.
        // ================================================================================

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void Pin3_DtDbfReader_NonExhaustiveNInference_ThrowsWhenFirstRecordContainsUnexpectedDot()
        {
            // DtDbfReader.cs:56-58: BADNUM has count==0, but its first record's sampled raw text
            // contains a '.', so neither inference `if` fires. `col` is left holding FIRST's already
            // table-owned DataColumn, and dt.Columns.Add(col) (line 81) attempts to add that same
            // instance a second time. RESEARCH.md flagged the exact exception type as UNVERIFIED
            // (DuplicateNameException predicted, ArgumentException plausible) -- empirically confirmed
            // here to be ArgumentException ("Column 'FIRST' already belongs to this table.").
            Assert.ThrowsExactly<ArgumentException>(() => DbfReader.ReadDbf(_pin3Path!));
        }

        // ================================================================================
        // Pin 4 (harness discovery): a MAPPED property whose column carries an unsupported type byte
        // still consumes zero bytes -- the residue Defect B's fix does NOT cover, because
        // `property != null` here (the POCO DOES declare the property), so the
        // `if (property == null) continue;` branch is never reached. Deferred to Phase 2 (API-04);
        // adding actual Memo support is Out of Scope for this milestone.
        // ================================================================================

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void Pin4_MappedPropertyWithUnsupportedTypeByte_ConsumesZeroBytes_MisalignsSubsequentField()
        {
            List<Pin4_UnsupportedTypeRecord> records = DbfReader.ReadDbf<Pin4_UnsupportedTypeRecord>(_pin4Path!);

            Assert.AreEqual(1, records.Count);
            Assert.AreEqual("PRE1", records[0].Before);

            // No switch arm matches 'M', and since Memofield IS a declared property, Defect B's
            // `continue` is never reached either -- the field is simply skipped with zero bytes read,
            // leaving Memofield at its never-assigned POCO default.
            Assert.AreEqual(string.Empty, records[0].Memofield);

            // AFTER reads MEMOFIELD's first 4 actual bytes ("1234") instead of its own written value
            // "POST". Note (D-10): this is exactly why plan 02 removed Sample.ASD rather than leaving
            // it declared -- an UNDECLARED column becomes unmapped, where plan 08's Defect B fix DOES
            // correctly read-and-discard its bytes. A DECLARED-but-unsupported-type column like this
            // one is not covered by that fix; the general remedy (a `default` arm that reads-and-
            // discards field.fieldLen bytes for any unhandled type) is deferred to Phase 2 (API-04).
            Assert.AreEqual("1234", records[0].After);
        }
    }
}
