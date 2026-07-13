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
    /// either defect being reintroduced.
    ///
    /// Plan 02-02 (Phase 2) has now also landed the Pin 3 fix (D-10, D-11): the DataTable reader's
    /// column-type inference no longer samples record text, and the row-fill numeric parse now agrees
    /// with its own gate. Pin 3's tests below were rewritten (same fixture bytes, corrected
    /// expectations, plus a new D-11 regression guard) to assert the CORRECT behavior.
    ///
    /// Plan 02-04 has now also landed the Pin 4 fix (D-08): DbfReader.cs's field-type switch gained a
    /// throwing default: arm, so a MAPPED property whose column carries an unsupported type byte now
    /// throws DbfFormatException with Reason == UnsupportedFieldType instead of silently consuming
    /// zero bytes and misaligning every subsequent field. Pin 4's test below was rewritten (same
    /// fixture bytes, corrected expectation) to assert the CORRECT behavior.
    ///
    /// With Pin 4 fixed, EVERY test in this file now asserts CORRECT behavior. This file's former
    /// standing hazard -- that its category was a MIX of pinned-bug and pinned-fix tests -- is now
    /// resolved. A green run of this file's KnownDefects category means exactly what it says: known
    /// defects, all fixed, all guarded against regression.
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
        private static string? _pin3LaterRecordPath;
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

            // ----- Pin 3 (FIXED, D-10): before the fix, DtDbfReader.cs's 'N' column-type inference
            // sampled only the first record's raw bytes. FIRST is a normal 'C' field so `col` was a
            // real, already-added DataColumn by the time BADNUM was processed. BADNUM has count==0 but
            // its first record's raw text contains a '.' ("1.23" via a raw string value, bypassing the
            // numeric formatter), so NEITHER of the old inference `if`s fired -- `col` still held
            // FIRST's DataColumn, and dt.Columns.Add(col) attempted to add that already-table-owned
            // instance again, throwing ArgumentException. After the fix, column type comes from
            // field.count alone (BADNUM's count==0 -> long), so this same fixture no longer throws.
            // Fixture bytes are UNCHANGED from before the fix -- only the test's expectations changed.
            _pin3Path = new DbfFileBuilder()
                .WithField("FIRST", 'C', 4)
                .WithField("BADNUM", 'N', 5, 0)
                .WithRecord(false, "ABCD", "1.23")
                .BuildToTempFile();

            // ----- Pin 3, D-11 regression guard (NEW): the sniff never looked past the first record,
            // so a stray decimal point in a LATER record was never covered by any existing test. Before
            // the fix, the row-fill numeric gate (decimal.TryParse) accepted "45.6" but the zero-scale
            // parse then called long.Parse("45.6"), which throws FormatException. Record 0's BADNUM is
            // a clean integer; record 1's BADNUM carries the stray decimal point.
            _pin3LaterRecordPath = new DbfFileBuilder()
                .WithField("FIRST", 'C', 4)
                .WithField("BADNUM", 'N', 5, 0)
                .WithRecord(false, "ABCD", "123")
                .WithRecord(false, "WXYZ", "45.6")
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
            foreach (string? path in new[] { _defectAPath, _defectBEqualLenPath, _defectBDiffLenPath, _pin3Path, _pin3LaterRecordPath, _pin4Path })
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
            DataTable table = DbfReader.ReadDataTable(_defectAPath!);
            Assert.AreEqual(records[0].Tstamp, (DateTime)table.Rows[0]["TSTAMP"]);
        }

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void DefectA_DataTablePath_ProducesCorrectTimestampAndSubsequentField()
        {
            // Contrast: DtDbfReader.cs:145-152 already handles 'T' correctly. The SAME fixture bytes,
            // read via the DataTable path, produce the CORRECT timestamp and the CORRECT subsequent
            // field -- proving the two readers genuinely diverge on Defect A.
            DataTable table = DbfReader.ReadDataTable(_defectAPath!);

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
        // Pin 3: FIXED by plan 02-02 -- DtDbfReader's 'N' column-type inference no longer samples
        // record text; it types every numeric column deterministically from the field descriptor's
        // own declared scale byte (field.count). The row-fill numeric parse was also aligned with its
        // own gate (D-11), closing a sibling crash on later records that no test previously covered.
        // The tests below now assert the CORRECT behavior and are the permanent regression guard
        // against either defect being reintroduced (same Pin3 fixture bytes as before the fix for the
        // first test -- only the expectation changed; the second test is a new fixture/guard for D-11).
        // ================================================================================

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void Pin3_Fixed_ZeroScaleNumericColumn_TypesFromDeclaredScale_DoesNotThrow()
        {
            // DtDbfReader.cs no longer samples BADNUM's first record's raw text ("1.23", a stray
            // decimal point in a count==0 column). Column typing now comes from field.count alone, so
            // the read completes without throwing and BADNUM is typed `long` regardless of what its
            // record text happens to look like.
            DataTable table = DbfReader.ReadDataTable(_pin3Path!);

            Assert.AreEqual(2, table.Columns.Count);
            Assert.AreEqual(typeof(string), table.Columns["FIRST"]!.DataType);
            Assert.AreEqual(typeof(long), table.Columns["BADNUM"]!.DataType);
        }

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void Pin3_Fixed_StrayDecimalPointInLaterRecord_DoesNotThrow()
        {
            // D-11 regression guard: before the fix, the row-fill numeric gate (decimal.TryParse)
            // accepted record 1's "45.6", but the zero-scale parse then called long.Parse("45.6"),
            // which throws FormatException -- a crash the first-record sniff never even looked at,
            // since it only ever sampled record 0. The parse now agrees with its own gate: it parses
            // as decimal first and converts to long, truncating the fractional part.
            DataTable table = DbfReader.ReadDataTable(_pin3LaterRecordPath!);

            Assert.AreEqual(2, table.Rows.Count);
            Assert.AreEqual(123L, table.Rows[0]["BADNUM"]);
            Assert.AreEqual(45L, table.Rows[1]["BADNUM"]);
        }

        // ================================================================================
        // Pin 4: FIXED by plan 02-04 -- DbfReader.cs's field-type switch gained a throwing default:
        // arm (D-08). A MAPPED property whose column carries an unsupported type byte no longer
        // consumes zero bytes and misaligns every subsequent field; it throws DbfFormatException with
        // Reason == UnsupportedFieldType instead. The test below now asserts the CORRECT behavior and
        // is the permanent regression guard against this defect being reintroduced (same fixture
        // bytes as before the fix -- only the expectation changed).
        // ================================================================================

        /// <summary>File-local fixture POCO for WR-02: a decimal-valued 'N' column mapped to int/long.</summary>
        internal class WR02_NarrowedNumericRecord
        {
            public string First { get; set; } = string.Empty;
            public int Badnum { get; set; }
        }

        /// <summary>
        /// WR-02: the D-11 fix (parse as decimal first, THEN narrow, so the parse accepts the same
        /// value set as its own gate) was applied to DtDbfReader but NOT to DbfReader -- even though
        /// the generic reader is the one Crossbow actually calls.
        ///
        /// IsNumber is backed by decimal.TryParse, so it accepts "45.6". The generic reader then called
        /// int.Parse("45.6") / long.Parse("45.6"), which throws an unwrapped FormatException. This is
        /// reachable for any 'N' column carrying a scale byte that a caller maps to an int or long
        /// property -- a perfectly reasonable mapping when the model only cares about whole units.
        ///
        /// This reuses the exact D-11 fixture (_pin3LaterRecordPath) that already guards the DataTable
        /// path, now asserted against the generic path too.
        /// </summary>
        [TestMethod]
        [TestCategory("KnownDefects")]
        public void WR02_Fixed_DecimalValuedNumericColumnMappedToInt_TruncatesInsteadOfThrowing()
        {
            List<WR02_NarrowedNumericRecord> records =
                DbfReader.ReadDbf<WR02_NarrowedNumericRecord>(_pin3LaterRecordPath!);

            Assert.AreEqual(2, records.Count);
            Assert.AreEqual(123, records[0].Badnum);

            // Record 1's BADNUM is "45.6". Before the fix, int.Parse threw FormatException here.
            Assert.AreEqual(45, records[1].Badnum);
        }

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void WR02_BothReaders_AgreeOnTheSameDecimalValuedNumericBytes()
        {
            // The two reader paths must not diverge on the same bytes -- the exact class of drift this
            // review's structural finding (WR-13) is about.
            List<WR02_NarrowedNumericRecord> records =
                DbfReader.ReadDbf<WR02_NarrowedNumericRecord>(_pin3LaterRecordPath!);
            DataTable table = DbfReader.ReadDataTable(_pin3LaterRecordPath!);

            Assert.AreEqual((long)records[0].Badnum, table.Rows[0]["BADNUM"]);
            Assert.AreEqual((long)records[1].Badnum, table.Rows[1]["BADNUM"]);
        }

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void Pin4_Fixed_MappedPropertyWithUnsupportedTypeByte_ThrowsDbfFormatException()
        {
            // No switch arm matches 'M', and since Memofield IS a declared property, the unmapped-
            // column read-and-discard guard is never reached either (D-09) -- this is exactly the
            // condition the throwing default: arm exists to catch.
            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDbf<Pin4_UnsupportedTypeRecord>(_pin4Path!));

            Assert.AreEqual(DbfFormatReason.UnsupportedFieldType, ex.Reason);
        }
    }
}
