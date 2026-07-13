using System.Data;
using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// Pins the four TEST-07 edge-case classes -- empty table, boundary numerics, padded/empty strings,
    /// invalid dates -- and the three readers' divergent missing-file contracts, all by exact value
    /// (D-01: pin CURRENT behavior, do not fix it here).
    ///
    /// Each fixture POCO is file-local (distinct from every other Phase 1 test file's POCO) to avoid a
    /// cross-file conflict within this execution wave.
    /// </summary>
    [TestClass]
    public class EdgeCaseTests
    {
        /// <summary>File-local fixture POCO for the empty-table scenario.</summary>
        internal class EmptyTableRecord
        {
            public long Qty { get; set; }
            public decimal Amount { get; set; }
            public string Code { get; set; } = string.Empty;
            public DateTime Adate { get; set; }
        }

        /// <summary>File-local fixture POCO for the boundary-numeric scenario.</summary>
        internal class BoundaryNumericRecord
        {
            public long MaxFit { get; set; }
            public int Neg { get; set; }
            public int Overflow { get; set; }
        }

        /// <summary>File-local fixture POCO for the padded/empty string scenario.</summary>
        internal class StringFieldRecord
        {
            public string Blank { get; set; } = string.Empty;
            public string Short { get; set; } = string.Empty;
        }

        /// <summary>File-local fixture POCO for the invalid-date scenario.</summary>
        internal class InvalidDateRecord
        {
            public DateTime Adate { get; set; }
        }

        /// <summary>File-local fixture POCO for the unset-timestamp scenario (CR-01).</summary>
        internal class UnsetTimestampRecord
        {
            public DateTime Tstamp { get; set; }
            public string Code { get; set; } = string.Empty;
        }

        /// <summary>
        /// Same fixture bytes, but TSTAMP is mapped to a string. CR-01's generic-reader variant
        /// computed the DateTime unconditionally, BEFORE checking the property type -- so an unset
        /// timestamp crashed even for a caller whose model never asked for a DateTime at all.
        /// </summary>
        internal class UnsetTimestampAsStringRecord
        {
            public string Tstamp { get; set; } = string.Empty;
            public string Code { get; set; } = string.Empty;
        }

        private static string? _emptyTablePath;
        private static string? _boundaryNumericPath;
        private static string? _boundaryOverflowPath;
        private static string? _stringFieldPath;
        private static string? _invalidDatePath;
        private static string? _unsetTimestampPath;

        [ClassInitialize]
        public static void ClassInitialize(TestContext _)
        {
            // 1. EMPTY TABLE: valid field descriptors, zero records. No .WithRecord() calls means the
            // builder's numRecords defaults to 0 -- no OverrideNumRecords needed for the "genuinely
            // empty" case.
            _emptyTablePath = new DbfFileBuilder()
                .WithField("QTY", 'N', 5, 0)
                .WithField("AMOUNT", 'N', 8, 2)
                .WithField("CODE", 'C', 6)
                .WithField("ADATE", 'D', 8)
                .BuildToTempFile();

            // 2. BOUNDARY NUMERIC VALUES -- split into two fixtures (plan 02-04), because one fixture
            // can no longer serve both the within-range and the overflow assertion.
            //
            // 2a. WITHIN RANGE: MAXFIT uses every digit position its 5-char field allows (99999 -- the
            // maximum value that fits the declared fieldLen); NEG is a negative value. Both parse
            // cleanly and the record completes and is added by value.
            _boundaryNumericPath = new DbfFileBuilder()
                .WithField("MAXFIT", 'N', 5, 0)
                .WithField("NEG", 'N', 6, 0)
                .WithField("OVERFLOW", 'N', 12, 0)
                .WithRecord(false, 99999, -500, 500)
                .BuildToTempFile();

            // 2b. OVERFLOW: OVERFLOW is a valid 12-digit decimal string that overflows its int
            // property. This is the RESOLVED design decision from this plan's objective: int.Parse
            // throws OverflowException, and it now PROPAGATES UNWRAPPED -- it is NOT wrapped in
            // DbfFormatException, because the same bytes read into a wider property (e.g. long) would
            // parse fine. The defect is in the caller's model class, not in the file's bytes (D-03,
            // D-07).
            _boundaryOverflowPath = new DbfFileBuilder()
                .WithField("MAXFIT", 'N', 5, 0)
                .WithField("NEG", 'N', 6, 0)
                .WithField("OVERFLOW", 'N', 12, 0)
                .WithRecord(false, 11111, 200, 999999999999L)
                .BuildToTempFile();

            // 3. EMPTY AND PADDED STRING FIELDS. BLANK is an empty value (the builder pads the entire
            // field width with spaces); SHORT is content narrower than its declared width.
            _stringFieldPath = new DbfFileBuilder()
                .WithField("BLANK", 'C', 6)
                .WithField("SHORT", 'C', 8)
                .WithRecord(false, "", "AB")
                .BuildToTempFile();

            // 4. INVALID DATE VALUES. DbfFileBuilder's 'D' encoder only accepts a real DateTime (it
            // cannot emit "00000000" directly), so we build a valid placeholder date and then patch the
            // 8 raw ADATE bytes to ASCII '0' after Build(). This is a single-field, single-record
            // fixture, so the byte offsets are fixed and known: header (32) + one descriptor (32) +
            // terminator (1) = headerLen 65; record 0 starts at byte 65 (1-byte delete flag), so ADATE
            // occupies bytes 66-73.
            byte[] invalidDateBytes = new DbfFileBuilder()
                .WithField("ADATE", 'D', 8)
                .WithRecord(false, new DateTime(2020, 1, 1))
                .Build();

            for (int i = 66; i < 74; i++)
            {
                invalidDateBytes = DbfFileBuilder.FlipByte(invalidDateBytes, i, (byte)'0');
            }

            _invalidDatePath = DbfFileBuilder.WriteToTempFile(invalidDateBytes);

            // 5. UNSET TIMESTAMP (CR-01). A 'T' column that has never been written is 8 ZERO bytes --
            // ordinary real-world Aloha data, not corruption. DbfFileBuilder's 'T' encoder requires a
            // real DateTime, so (as with the invalid-date fixture above) we build a valid timestamp and
            // then zero its 8 raw bytes after Build(). Every other 'T' test in the suite writes a
            // NON-ZERO timestamp, which is precisely why nothing covered this.
            //
            // Offsets: header (32) + two descriptors (64) + terminator (1) = headerLen 97. Record 0
            // starts at byte 97 with its 1-byte delete flag, so TSTAMP occupies bytes 98-105 and CODE
            // (present to prove the cursor still advances the full 8 bytes) occupies 106-109.
            byte[] unsetTimestampBytes = new DbfFileBuilder()
                .WithField("TSTAMP", 'T', 8)
                .WithField("CODE", 'C', 4)
                .WithRecord(false, new DateTime(2023, 5, 10, 14, 30, 0), "WXYZ")
                .Build();

            for (int i = 98; i < 106; i++)
            {
                unsetTimestampBytes = DbfFileBuilder.FlipByte(unsetTimestampBytes, i, 0x00);
            }

            _unsetTimestampPath = DbfFileBuilder.WriteToTempFile(unsetTimestampBytes);
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            foreach (string? path in new[] { _emptyTablePath, _boundaryNumericPath, _boundaryOverflowPath, _stringFieldPath, _invalidDatePath, _unsetTimestampPath })
            {
                if (path != null && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }

        [TestMethod]
        public void EmptyTable_ReadDbfGeneric_ReturnsEmptyListWithoutThrowing()
        {
            List<EmptyTableRecord> records = DbfReader.ReadDbf<EmptyTableRecord>(_emptyTablePath!);

            Assert.AreEqual(0, records.Count);
        }

        [TestMethod]
        public void EmptyTable_ReadDbfDataTable_HasZeroRowsButPreservesColumnsAndTypes()
        {
            DataTable table = DbfReader.ReadDataTable(_emptyTablePath!);

            Assert.AreEqual(0, table.Rows.Count);
            Assert.AreEqual(4, table.Columns.Count);

            Assert.AreEqual(typeof(long), table.Columns["QTY"]!.DataType);
            Assert.AreEqual(typeof(decimal), table.Columns["AMOUNT"]!.DataType);
            Assert.AreEqual(typeof(string), table.Columns["CODE"]!.DataType);
            Assert.AreEqual(typeof(DateTime), table.Columns["ADATE"]!.DataType);
        }

        [TestMethod]
        public void BoundaryNumerics_ValuesWithinRange_ParseByValue()
        {
            List<BoundaryNumericRecord> records = DbfReader.ReadDbf<BoundaryNumericRecord>(_boundaryNumericPath!);

            Assert.AreEqual(1, records.Count);
            Assert.AreEqual(99999L, records[0].MaxFit);
            Assert.AreEqual(-500, records[0].Neg);
        }

        [TestMethod]
        public void BoundaryNumerics_OverflowingValue_PropagatesUnwrappedOverflowException()
        {
            // Resolved design decision (this plan's objective): the overflow surfaces AS ITSELF, not
            // wrapped in DbfFormatException. The same bytes read into a wider property would parse
            // fine -- the defect is in the caller's model class, not the file's bytes (D-03, D-07).
            Assert.ThrowsExactly<OverflowException>(
                () => DbfReader.ReadDbf<BoundaryNumericRecord>(_boundaryOverflowPath!));
        }

        [TestMethod]
        public void PaddedStringFields_ReadDbfGeneric_TrimsBlankToEmptyAndShortToContent()
        {
            List<StringFieldRecord> records = DbfReader.ReadDbf<StringFieldRecord>(_stringFieldPath!);

            Assert.AreEqual(1, records.Count);

            // 'C' values come back TRIMMED from ReadDbf<T>() (DbfReader.cs:124-125).
            Assert.AreEqual(string.Empty, records[0].Blank);
            Assert.AreEqual("AB", records[0].Short);
        }

        [TestMethod]
        public void PaddedStringFields_ReadDbfDataTable_KeepsSpacesUntrimmed()
        {
            DataTable table = DbfReader.ReadDataTable(_stringFieldPath!);

            Assert.AreEqual(1, table.Rows.Count);

            // The DataTable path does NOT trim 'C' (DtDbfReader.cs:122) -- untrimmed, space-padded to
            // the declared field width.
            Assert.AreEqual("      ", table.Rows[0]["BLANK"]);
            Assert.AreEqual("AB      ", table.Rows[0]["SHORT"]);
        }

        [TestMethod]
        public void InvalidDate_ReadDbfGeneric_LeavesPropertyAtDateTimeMinValue()
        {
            List<InvalidDateRecord> records = DbfReader.ReadDbf<InvalidDateRecord>(_invalidDatePath!);

            Assert.AreEqual(1, records.Count);

            // "00000000" parses to year/month/day all 0; new DateTime(0, 0, 0) throws
            // ArgumentOutOfRangeException, swallowed at DbfReader.cs:148-151, leaving the property at
            // its never-assigned default: DateTime.MinValue.
            Assert.AreEqual(DateTime.MinValue, records[0].Adate);
        }

        [TestMethod]
        public void InvalidDate_ReadDbfDataTable_CellStaysDBNull()
        {
            DataTable table = DbfReader.ReadDataTable(_invalidDatePath!);

            Assert.AreEqual(1, table.Rows.Count);

            // DtDbfReader.cs defaults every 'D' cell to DBNull.Value and only overwrites it when the
            // parsed year is > 1900 (line 134); year 0 never clears that default.
            Assert.AreEqual(DBNull.Value, table.Rows[0]["ADATE"]);
        }

        // ================================================================================
        // CR-01: an all-zero 'T' field is an UNSET timestamp -- ordinary real-world data, not
        // corruption. It used to crash both readers with an unwrapped ArgumentOutOfRangeException
        // (Julian day 0 evaluates to the year -4713, which DateTime cannot represent), an exception
        // neither documented on the public readers nor catchable by a caller who followed their docs.
        // ================================================================================

        [TestMethod]
        public void UnsetTimestamp_ReadDbfGeneric_LeavesPropertyAtDateTimeMinValue_DoesNotThrow()
        {
            List<UnsetTimestampRecord> records = DbfReader.ReadDbf<UnsetTimestampRecord>(_unsetTimestampPath!);

            Assert.AreEqual(1, records.Count);

            // No DateTime is representable, so the property stays at its never-assigned default --
            // mirroring the 'D' arm's existing invalid-date behavior.
            Assert.AreEqual(DateTime.MinValue, records[0].Tstamp);

            // The cursor still advanced the full 8 bytes: CODE reads its OWN value, not TSTAMP's.
            Assert.AreEqual("WXYZ", records[0].Code);
        }

        [TestMethod]
        public void UnsetTimestamp_MappedToStringProperty_DoesNotThrow()
        {
            // The generic reader used to convert the timestamp BEFORE checking the property type, so
            // this crashed even though the model never asked for a DateTime.
            List<UnsetTimestampAsStringRecord> records =
                DbfReader.ReadDbf<UnsetTimestampAsStringRecord>(_unsetTimestampPath!);

            Assert.AreEqual(1, records.Count);
            Assert.AreEqual("WXYZ", records[0].Code);
        }

        [TestMethod]
        public void UnsetTimestamp_ReadDbfDataTable_CellStaysDBNull_DoesNotThrow()
        {
            DataTable table = DbfReader.ReadDataTable(_unsetTimestampPath!);

            Assert.AreEqual(1, table.Rows.Count);

            // DBNull, matching the 'D' arm's no-value convention on this same path.
            Assert.AreEqual(DBNull.Value, table.Rows[0]["TSTAMP"]);
            Assert.AreEqual("WXYZ", table.Rows[0]["CODE"]);
        }

        [TestMethod]
        public void MissingFile_AllThreeReaders_ThrowFileNotFoundException()
        {
            // A missing file throws the NATIVE FileNotFoundException from all three entry points --
            // NOT DbfFormatException (D-02/D-03) -- because the parser never looked at a byte, so a
            // format exception would be lying about what failed.
            string missingPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}-missing.dbf");
            Assert.IsFalse(File.Exists(missingPath));

            Assert.ThrowsExactly<FileNotFoundException>(() => DbfReader.ReadDbf<EmptyTableRecord>(missingPath));
            Assert.ThrowsExactly<FileNotFoundException>(() => DbfReader.ReadDataTable(missingPath));
            Assert.ThrowsExactly<FileNotFoundException>(() => new DbfFieldReader().ReadDbf(missingPath));
        }
    }
}
