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

        private static readonly DateTime DefectATimestampValue = new DateTime(2023, 5, 10, 14, 30, 0);

        private static string? _defectAPath;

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
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            foreach (string? path in new[] { _defectAPath })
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
    }
}
