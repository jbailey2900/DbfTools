using System.Data;
using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// Standing home for every current-behavior defect the characterization harness surfaces (D-02).
    ///
    /// Every test in this class pins the parser's CURRENT, WRONG behavior and PASSES against the
    /// unfixed code -- on purpose (D-01, D-05 step 2). These are Feathers-style characterization
    /// tests: they exist so plan 08 can fix Defect A and Defect B with a net under it. When plan 08
    /// lands its fix, the corresponding test method below will go RED. That red is the SUCCESS
    /// signal proving the fix changed exactly what it intended to change -- not a regression.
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

        private static readonly DateTime DefectATimestampValue = new DateTime(2023, 5, 10, 14, 30, 0);

        private static string? _defectAPath;
        private static string? _defectBEqualLenPath;
        private static string? _defectBDiffLenPath;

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
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            foreach (string? path in new[] { _defectAPath, _defectBEqualLenPath, _defectBDiffLenPath })
            {
                if (path != null && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }

        // ================================================================================
        // Defect A: 'T' field consumes ZERO bytes (DbfReader.cs:80-190, no 'T' case) and
        // misaligns every subsequent field. Fixed by plan 08's Defect A fix (adding a 'T' case
        // mirroring DtDbfReader.cs:145-152).
        // ================================================================================

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void DefectA_TimestampFieldConsumesZeroBytes_MisalignsSubsequentCodeField()
        {
            List<DefectA_TimestampRecord> records = DbfReader.ReadDbf<DefectA_TimestampRecord>(_defectAPath!);

            Assert.AreEqual(1, records.Count);

            // No switch arm ever assigns Tstamp -- it is left at its never-touched POCO default.
            Assert.AreEqual(DateTime.MinValue, records[0].Tstamp);

            // CODE reads the first 4 bytes of TSTAMP's own raw 8-byte encoding (little-endian Int32
            // Julian day 2460075, i.e. bytes 0xAB 0x89 0x25 0x00) instead of its written value "WXYZ".
            // Encoding.ASCII.GetString replaces each byte > 0x7F with '?' (0x3F); byte 0x25 is the
            // printable '%'; byte 0x00 survives as an embedded NUL, which String.Trim() does not strip
            // (NUL is not whitespace) -- so the pin is the exact 4-character string actually observed.
            Assert.AreEqual("??%\0", records[0].Code);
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
        // Defect B: an unmapped column's `continue` (DbfReader.cs:70-76) skips to the next field
        // WITHOUT reading its fieldLen bytes, desyncing the cursor for every subsequent field.
        // Fixed by plan 08's Defect B fix (read-and-discard the skipped field's bytes before
        // continuing).
        //
        // CONSUMER-VISIBLE BEHAVIOR CHANGE (for Phase 7 / DOCS-02): fixing Defect B changes what
        // ReadDbf<T>() returns for any real Aloha table containing a column Crossbow's model class
        // does not declare. Crossbow is silently reading MISALIGNED GARBAGE in that case today. The
        // fix is strictly correct, but it is a live behavior change, not a no-op.
        // ================================================================================

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void DefectB_UnmappedColumn_DesyncsCursor_EqualLengthOrphanAndOmega()
        {
            List<DefectB_UnmappedColumnRecord> records =
                DbfReader.ReadDbf<DefectB_UnmappedColumnRecord>(_defectBEqualLenPath!);

            Assert.AreEqual(1, records.Count);

            // ALPHA precedes the unmapped ORPHAN column, so it reads correctly.
            Assert.AreEqual("AAAAAA", records[0].Alpha);

            // OMEGA reads ORPHAN's 6 bytes (the cursor never advanced past them) instead of its own
            // written value "WWWWWW".
            Assert.AreEqual("OOOOOO", records[0].Omega);
        }

        [TestMethod]
        [TestCategory("KnownDefects")]
        public void DefectB_UnmappedColumn_DesyncsCursor_DifferentLength_MagnitudeTracksFieldLen()
        {
            List<DefectB_UnmappedColumnRecord> records =
                DbfReader.ReadDbf<DefectB_UnmappedColumnRecord>(_defectBDiffLenPath!);

            Assert.AreEqual(1, records.Count);
            Assert.AreEqual("AAAAAA", records[0].Alpha);

            // ORPHAN is now only 3 bytes (was 6). OMEGA reads ORPHAN's 3 bytes ("OOO") followed by the
            // first 3 bytes of its OWN actual value ("WWW") -- the desync magnitude tracks ORPHAN's
            // fieldLen exactly, proving the defect is driven by the skipped field's declared length
            // and not by something incidental.
            Assert.AreEqual("OOOWWW", records[0].Omega);
        }
    }
}
