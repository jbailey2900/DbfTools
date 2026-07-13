using System.Data;
using System.Reflection;
using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// One test per <see cref="DbfFormatReason"/> member (six), asserting the SPECIFIC reason a
    /// corrupted fixture provokes -- not merely that something threw. Also makes ROADMAP criterion #2
    /// executable: the truncated case and the valid zero-record case are asserted distinctly, in this
    /// same file, so the difference between "a defect was detected" and "there was nothing to read" is
    /// visible in one place.
    /// </summary>
    [TestClass]
    public class DbfFormatExceptionTests
    {
        private const int HeaderSize = 32;
        private const int DescriptorSize = 32;

        /// <summary>File-local fixture POCO for the generic-reader reason tests.</summary>
        internal class FormatFixtureRecord
        {
            public string Code { get; set; } = string.Empty;
        }

        /// <summary>File-local fixture POCO declaring a property for the unsupported-type-byte column.</summary>
        internal class UnsupportedTypeRecord
        {
            public string Before { get; set; } = string.Empty;
            public string Weird { get; set; } = string.Empty;
            public string After { get; set; } = string.Empty;
        }

        /// <summary>File-local fixture POCO for the descriptors-overrun-record-buffer case (CR-02).</summary>
        internal class OverrunRecord
        {
            public string Code { get; set; } = string.Empty;
            public bool Flag { get; set; }
        }

        private static readonly List<string> _tempPaths = new();

        [ClassCleanup]
        public static void ClassCleanup()
        {
            foreach (string path in _tempPaths)
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }

        private static string Track(string path)
        {
            _tempPaths.Add(path);
            return path;
        }

        [TestMethod]
        public void FileTooShortForHeader_GenericReader_ThrowsWithReason()
        {
            // A raw byte array shorter than the 32-byte header, written directly (not via the
            // builder's Build(), which always emits a structurally complete file).
            string path = Track(DbfFileBuilder.WriteToTempFile(new byte[10]));

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDbf<FormatFixtureRecord>(path));

            Assert.AreEqual(DbfFormatReason.FileTooShortForHeader, ex.Reason);
        }

        [TestMethod]
        [Timeout(5000)]
        public void MissingFieldDescriptorTerminator_GenericReader_ThrowsWithReason_WithinTimeout()
        {
            byte[] fullBytes = new DbfFileBuilder()
                .WithField("CODE", 'C', 4)
                .WithRecord(false, "ABCD")
                .Build();

            // Truncate to exactly the header + one field descriptor (32 + 32 = 64 bytes), dropping the
            // 0x0D terminator and everything after it. This is the file that used to loop forever
            // (D-06b / T-02-02) -- the [Timeout] attribute above fails the run rather than hanging it
            // if that regression is ever reintroduced.
            var truncated = new byte[HeaderSize + DescriptorSize];
            Array.Copy(fullBytes, truncated, truncated.Length);
            string path = Track(DbfFileBuilder.WriteToTempFile(truncated));

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDbf<FormatFixtureRecord>(path));

            Assert.AreEqual(DbfFormatReason.MissingFieldDescriptorTerminator, ex.Reason);
        }

        [TestMethod]
        public void TruncatedFieldDescriptor_GenericReader_ThrowsWithReason_NotTruncatedRecordData()
        {
            byte[] fullBytes = new DbfFileBuilder()
                .WithField("CODE", 'C', 4)
                .WithField("NAME", 'C', 8)
                .WithRecord(false, "ABCD", "NAMEHERE")
                .Build();

            // Truncate half-way through the SECOND field descriptor: header (32) + CODE's full
            // descriptor (32) + 16 bytes of NAME's 32-byte descriptor. The descriptor loop reads a
            // non-terminator byte, seeks back, and its 32-byte read comes up 16 bytes short.
            var truncated = new byte[HeaderSize + DescriptorSize + 16];
            Array.Copy(fullBytes, truncated, truncated.Length);
            string path = Track(DbfFileBuilder.WriteToTempFile(truncated));

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDbf<FormatFixtureRecord>(path));

            // WR-14: a truncated DESCRIPTOR is its own defect. Reporting TruncatedRecordData here --
            // whose contract is "the file was truncated mid-RECORD" -- would be a false diagnosis and
            // would make the reason code mean two different things.
            Assert.AreEqual(DbfFormatReason.TruncatedFieldDescriptor, ex.Reason);
            Assert.AreNotEqual(DbfFormatReason.TruncatedRecordData, ex.Reason);
        }

        [TestMethod]
        public void InvalidHeaderLength_GenericReader_ThrowsWithReason()
        {
            string path = Track(new DbfFileBuilder()
                .WithField("CODE", 'C', 4)
                .WithRecord(false, "ABCD")
                .OverrideHeaderLen(10)
                .BuildToTempFile());

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDbf<FormatFixtureRecord>(path));

            Assert.AreEqual(DbfFormatReason.InvalidHeaderLength, ex.Reason);
        }

        [TestMethod]
        public void InvalidRecordLength_GenericReader_ThrowsWithReason()
        {
            string path = Track(new DbfFileBuilder()
                .WithField("CODE", 'C', 4)
                .WithRecord(false, "ABCD")
                .OverrideRecordLen(0)
                .BuildToTempFile());

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDbf<FormatFixtureRecord>(path));

            Assert.AreEqual(DbfFormatReason.InvalidRecordLength, ex.Reason);
        }

        /// <summary>
        /// CR-02: field descriptors that declare MORE bytes per record than the header's recordLen can
        /// hold used to drive the fixed-size in-buffer reads (ReadByte for 'L', ReadInt32 for 'T') off
        /// the end of the record buffer, throwing a raw EndOfStreamException.
        ///
        /// EndOfStreamException derives from IOException -- and DbfFormatException's own remarks cite,
        /// as the design justification for NOT deriving from IOException, that "a caller's
        /// catch (IOException) will not accidentally swallow a format defect." A format defect
        /// surfacing as an IOException voided exactly that guarantee.
        ///
        /// OffsetSensitivityTests corrupts fieldLen DOWNWARD (6 -> 5), which shrinks the total and can
        /// never trigger this. These tests corrupt it UPWARD, which is the uncovered direction.
        /// </summary>
        [TestMethod]
        public void DescriptorsExceedingRecordLength_GenericReader_ThrowsDbfFormatException_NotEndOfStream()
        {
            string path = Track(DbfFileBuilder.WriteToTempFile(BuildDescriptorOverrunBytes()));

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDbf<OverrunRecord>(path));

            Assert.AreEqual(DbfFormatReason.InvalidRecordLength, ex.Reason);
        }

        [TestMethod]
        public void DescriptorsExceedingRecordLength_DataTableReader_ThrowsDbfFormatException_NotEndOfStream()
        {
            string path = Track(DbfFileBuilder.WriteToTempFile(BuildDescriptorOverrunBytes()));

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDataTable(path));

            Assert.AreEqual(DbfFormatReason.InvalidRecordLength, ex.Reason);
        }

        [TestMethod]
        public void DescriptorsExceedingRecordLength_NeverSurfacesAsAnIOException()
        {
            // The contract DbfFormatException's <remarks> promises, asserted directly: a caller who
            // catches IOException must NOT catch a format defect. EndOfStreamException IS an
            // IOException, so this test fails if the overrun is ever reintroduced.
            string path = Track(DbfFileBuilder.WriteToTempFile(BuildDescriptorOverrunBytes()));

            try
            {
                DbfReader.ReadDbf<OverrunRecord>(path);
                Assert.Fail("Expected a DbfFormatException for descriptors that overrun the record buffer.");
            }
            catch (IOException ex)
            {
                Assert.Fail($"A format defect surfaced as an IOException ({ex.GetType().Name}), " +
                            "defeating DbfFormatException's stated design guarantee.");
            }
            catch (DbfFormatException)
            {
                // Correct: the defect is reported as a format defect, not an IO failure.
            }
        }

        /// <summary>
        /// A file whose CODE descriptor claims 200 bytes while the header still declares the true
        /// 6-byte record length (1 delete flag + 4 for CODE + 1 for FLAG). CODE's fieldLen byte sits at
        /// header (32) + 16 (fieldLen's offset within a 32-byte FieldDescriptor) = 48.
        /// </summary>
        private static byte[] BuildDescriptorOverrunBytes()
        {
            byte[] bytes = new DbfFileBuilder()
                .WithField("CODE", 'C', 4)
                .WithField("FLAG", 'L', 1)
                .WithRecord(false, "ABCD", true)
                .Build();

            return DbfFileBuilder.FlipByte(bytes, HeaderSize + 16, 200);
        }

        [TestMethod]
        public void HeaderLenSmallerThanItsOwnDescriptorBlock_ThrowsInsteadOfSilentlyReadingGarbage()
        {
            // WR-05: headerLen 32 passes the ">= 32" minimum check, but the file's own descriptor block
            // does not end until byte 65. Seeking to 32 lands the record reads in the MIDDLE OF THE
            // HEADER, so every record parses to garbage -- with no exception at all. This is the last
            // silent-misparse hole in the header.
            string path = Track(new DbfFileBuilder()
                .WithField("CODE", 'C', 4)
                .WithRecord(false, "ABCD")
                .OverrideHeaderLen(32)
                .BuildToTempFile());

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDbf<FormatFixtureRecord>(path));

            Assert.AreEqual(DbfFormatReason.InvalidHeaderLength, ex.Reason);
        }

        [TestMethod]
        public void HeaderLenLargerThanItsOwnDescriptorBlock_IsAccepted_TrailingHeaderSlackIsLegal()
        {
            // The cross-check above is deliberately one-sided. A headerLen LARGER than the descriptor
            // block end is legal -- Visual FoxPro appends a 263-byte backlink block after the 0x0D
            // terminator. Rejecting it would refuse files the library reads correctly. (A headerLen
            // that is too large is loud on its own anyway: it pushes the record reads past EOF, which
            // the short-read check already reports as TruncatedRecordData.)
            //
            // Here the true headerLen is 65 and the record is 5 bytes; declaring 66 consumes one byte
            // of slack, and the file still has enough bytes for the record, so the read must succeed.
            byte[] bytes = new DbfFileBuilder()
                .WithField("CODE", 'C', 4)
                .WithRecord(false, "ABCD")
                .OverrideHeaderLen(66)
                .Build();

            // Insert the one byte of "slack" the oversized headerLen claims, so the record still fits.
            var padded = new byte[bytes.Length + 1];
            Array.Copy(bytes, 0, padded, 0, 65);
            padded[65] = 0x00;
            Array.Copy(bytes, 65, padded, 66, bytes.Length - 65);

            string path = Track(DbfFileBuilder.WriteToTempFile(padded));

            List<FormatFixtureRecord> records = DbfReader.ReadDbf<FormatFixtureRecord>(path);

            Assert.AreEqual(1, records.Count);
            Assert.AreEqual("ABCD", records[0].Code);
        }

        [TestMethod]
        public void NegativeRecordCount_GenericReader_ThrowsWithReason_RatherThanSilentlyReturningEmpty()
        {
            // WR-04: numRecords is a signed Int32, so a negative value is representable on disk. The
            // record loop `for (counter = 0; counter <= numRecords - 1; ...)` then runs ZERO times and
            // returns an EMPTY result with no error -- indistinguishable from a legitimately empty
            // table. A corrupt file must be loud, not silently empty.
            string path = Track(new DbfFileBuilder()
                .WithField("CODE", 'C', 4)
                .WithRecord(false, "ABCD")
                .OverrideNumRecords(-1)
                .BuildToTempFile());

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDbf<FormatFixtureRecord>(path));

            Assert.AreEqual(DbfFormatReason.InvalidRecordCount, ex.Reason);
        }

        [TestMethod]
        public void NegativeRecordCount_DataTableReader_ThrowsWithReason()
        {
            string path = Track(new DbfFileBuilder()
                .WithField("CODE", 'C', 4)
                .WithRecord(false, "ABCD")
                .OverrideNumRecords(-1)
                .BuildToTempFile());

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDataTable(path));

            Assert.AreEqual(DbfFormatReason.InvalidRecordCount, ex.Reason);
        }

        [TestMethod]
        public void TruncatedRecordData_GenericReader_ThrowsWithReason()
        {
            // Declare 5 records in the header but only write 1 -- the record loop's short read on the
            // second iteration throws (D-06e).
            string path = Track(new DbfFileBuilder()
                .WithField("CODE", 'C', 4)
                .WithRecord(false, "ABCD")
                .OverrideNumRecords(5)
                .BuildToTempFile());

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDbf<FormatFixtureRecord>(path));

            Assert.AreEqual(DbfFormatReason.TruncatedRecordData, ex.Reason);
        }

        [TestMethod]
        public void UnsupportedFieldType_GenericReader_MappedPropertyWithUndecodableTypeByte_ThrowsWithReason()
        {
            byte[] bytes = new DbfFileBuilder()
                .WithField("BEFORE", 'C', 4)
                .WithField("WEIRD", 'C', 4)
                .WithField("AFTER", 'C', 4)
                .WithRecord(false, "PRE1", "WXYZ", "PST1")
                .Build();

            // Patch WEIRD's field descriptor type byte from 'C' to an unhandled value -- the same
            // Pin 4 construction used in KnownDefectsTests.cs. Offset: header (32) + BEFORE's
            // descriptor (32) + 11 (type byte offset within a 32-byte FieldDescriptor) = 75.
            bytes = DbfFileBuilder.FlipByte(bytes, 75, (byte)'M');
            string path = Track(DbfFileBuilder.WriteToTempFile(bytes));

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDbf<UnsupportedTypeRecord>(path));

            Assert.AreEqual(DbfFormatReason.UnsupportedFieldType, ex.Reason);
        }

        [TestMethod]
        public void UnsupportedTypeInDataTablePath_ThrowsDbfFormatException()
        {
            // Same fixture construction as the generic-reader sibling test above: build a normal
            // character column, then flip the field descriptor's type byte to an unhandled value.
            byte[] bytes = new DbfFileBuilder()
                .WithField("BEFORE", 'C', 4)
                .WithField("WEIRD", 'C', 4)
                .WithField("AFTER", 'C', 4)
                .WithRecord(false, "PRE1", "WXYZ", "PST1")
                .Build();

            // Offset: header (32) + BEFORE's descriptor (32) + 11 (type byte offset within a
            // 32-byte FieldDescriptor) = 75.
            bytes = DbfFileBuilder.FlipByte(bytes, 75, (byte)'M');
            string path = Track(DbfFileBuilder.WriteToTempFile(bytes));

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDataTable(path));

            Assert.AreEqual(DbfFormatReason.UnsupportedFieldType, ex.Reason);
        }

        [TestMethod]
        public void ZeroRecords_ValidFile_ReturnsEmptyResultWithoutThrowing_DistinctFromTruncatedCase()
        {
            // A structurally valid file declaring zero records must NOT throw -- distinct from the
            // truncated case above, which declares MORE records than were written. Asserted for both
            // the generic reader and the DataTable reader in this same file (ROADMAP criterion #2).
            string path = Track(new DbfFileBuilder()
                .WithField("CODE", 'C', 4)
                .BuildToTempFile());

            List<FormatFixtureRecord> records = DbfReader.ReadDbf<FormatFixtureRecord>(path);
            Assert.AreEqual(0, records.Count);

            DataTable table = DbfReader.ReadDataTable(path);
            Assert.AreEqual(0, table.Rows.Count);
        }

        [TestMethod]
        public void DuplicateColumnNames_DataTableReader_ThrowsDbfFormatException_NotDuplicateNameException()
        {
            // WR-08: real DBF files in the wild do contain duplicate column names. dt.Columns.Add()
            // threw a raw DuplicateNameException -- undocumented and not a DbfFormatException, so a
            // caller who followed the XML docs would not be catching it.
            string path = Track(new DbfFileBuilder()
                .WithField("CODE", 'C', 4)
                .WithField("CODE", 'C', 4)
                .WithRecord(false, "ABCD", "WXYZ")
                .BuildToTempFile());

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDataTable(path));

            Assert.AreEqual(DbfFormatReason.DuplicateFieldName, ex.Reason);
        }

        [TestMethod]
        public void NumericValueTooWideForLongColumn_DataTableReader_DoesNotThrowOverflowException()
        {
            // WR-08: an 'N' field of fieldLen 20 is legal and can hold a value beyond long.MaxValue.
            // It passes the decimal.TryParse gate, and the unguarded `(long)parsed` cast on a
            // zero-scale column then threw a raw, unwrapped OverflowException.
            //
            // 99999999999999999999 (20 nines) parses as a decimal but does not fit a long.
            string path = Track(new DbfFileBuilder()
                .WithField("HUGE", 'N', 20, 0)
                .WithRecord(false, "99999999999999999999")
                .BuildToTempFile());

            DataTable table = DbfReader.ReadDataTable(path);

            Assert.AreEqual(1, table.Rows.Count);

            // The file is not malformed, so this must not throw. The value does not fit the `long`
            // column type the reader chose, so it lands as DBNull -- this path's no-value convention.
            Assert.AreEqual(DBNull.Value, table.Rows[0]["HUGE"]);
        }

        /// <summary>
        /// WR-03: Offset is documented as "the byte offset within the FILE at which the defect was
        /// detected". Two throw sites violated that outright:
        ///
        ///   - DbfReader's default: arm passed recReader.BaseStream.Position -- a position inside the
        ///     record's own small MemoryStream. It reported offsets like 4, i.e. inside the HEADER.
        ///   - DtDbfReader passed field.address -- the descriptor's on-disk "field address" byte, which
        ///     essentially every DBF writer (including this repo's own DbfFileBuilder) hardcodes to 0.
        ///     Offset was therefore ALWAYS 0.
        ///
        /// An offset that reports a plausible-but-wrong number is worse than one that reports nothing:
        /// it sends someone hex-editing the wrong part of the file.
        /// </summary>
        [TestMethod]
        public void UnsupportedFieldType_GenericReader_OffsetPointsIntoTheRecordData_NotIntoTheHeader()
        {
            byte[] bytes = new DbfFileBuilder()
                .WithField("BEFORE", 'C', 4)
                .WithField("WEIRD", 'C', 4)
                .WithField("AFTER", 'C', 4)
                .WithRecord(false, "PRE1", "WXYZ", "PST1")
                .Build();

            bytes = DbfFileBuilder.FlipByte(bytes, 75, (byte)'M');
            string path = Track(DbfFileBuilder.WriteToTempFile(bytes));

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDbf<UnsupportedTypeRecord>(path));

            // headerLen = 32 + (3 * 32) + 1 = 129, so record 0 starts at byte 129. The defect is
            // detected while reading WEIRD, i.e. after the delete flag (1) and BEFORE (4): offset 134.
            const int HeaderLen = HeaderSize + (3 * DescriptorSize) + 1;
            Assert.AreEqual(HeaderLen + 1 + 4, ex.Offset);

            // The load-bearing property, stated independently of the arithmetic above: the offset must
            // land in the RECORD DATA, not in the header, and must be inside the file.
            Assert.IsTrue(ex.Offset >= HeaderLen,
                $"Offset {ex.Offset} points into the header. It is documented as a FILE offset.");
            Assert.IsTrue(ex.Offset < bytes.Length,
                $"Offset {ex.Offset} points past the end of the {bytes.Length}-byte file.");
        }

        [TestMethod]
        public void DuplicateFieldName_DataTableReader_OffsetPointsAtTheOffendingDescriptor_NotZero()
        {
            string path = Track(new DbfFileBuilder()
                .WithField("CODE", 'C', 4)
                .WithField("CODE", 'C', 4)
                .WithRecord(false, "ABCD", "WXYZ")
                .BuildToTempFile());

            DbfFormatException ex = Assert.ThrowsExactly<DbfFormatException>(
                () => DbfReader.ReadDataTable(path));

            // The SECOND descriptor is the offender: header (32) + one descriptor (32) = byte 64.
            Assert.AreEqual(HeaderSize + DescriptorSize, ex.Offset);

            // Before the fix this was field.address, which DbfFileBuilder (like essentially every real
            // DBF writer) hardcodes to 0 -- so the offset was always a meaningless 0.
            Assert.AreNotEqual(0, ex.Offset, "Offset is 0 -- it is still reporting field.address, not a file offset.");
        }

        [TestMethod]
        public void DbfFormatException_CannotBeConstructedWithoutAnExplicitReason()
        {
            // WR-06: DbfFormatException used to carry three extra constructors (parameterless,
            // (string), and (string, Exception)) that existed only to satisfy the CA1032 analyzer.
            // Nothing called them, and every one of them handed the caller a FALSE diagnosis: the enum
            // has no zero-valued "unspecified" member, so Reason defaulted to FileTooShortForHeader --
            // a specific, meaningful, and in those cases wrong reason.
            //
            //     new DbfFormatException("anything at all").Reason == FileTooShortForHeader
            //
            // Reason exists so a caller can tell one defect from another; a constructor that fabricates
            // a diagnosis defeats it. There must be exactly ONE way to construct this type.
            ConstructorInfo[] constructors = typeof(DbfFormatException)
                .GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

            Assert.AreEqual(1, constructors.Length,
                "DbfFormatException must have exactly one constructor. Any constructor that does not take " +
                "an explicit DbfFormatReason silently reports FileTooShortForHeader.");

            ParameterInfo[] parameters = constructors[0].GetParameters();
            Assert.AreEqual(3, parameters.Length);
            Assert.AreEqual(typeof(DbfFormatReason), parameters[0].ParameterType);
            Assert.AreEqual(typeof(long), parameters[1].ParameterType);
            Assert.AreEqual(typeof(string), parameters[2].ParameterType);
        }

        [TestMethod]
        public void MissingFile_AllThreeReaders_ThrowFileNotFoundException()
        {
            // A missing file throws the NATIVE FileNotFoundException -- NOT DbfFormatException
            // (D-02/D-03) -- because the parser never looked at a byte.
            string missingPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}-missing.dbf");
            Assert.IsFalse(File.Exists(missingPath));

            Assert.ThrowsExactly<FileNotFoundException>(() => DbfReader.ReadDbf<FormatFixtureRecord>(missingPath));
            Assert.ThrowsExactly<FileNotFoundException>(() => DbfReader.ReadDataTable(missingPath));
            Assert.ThrowsExactly<FileNotFoundException>(() => new DbfFieldReader().ReadDbf(missingPath));
        }
    }
}
