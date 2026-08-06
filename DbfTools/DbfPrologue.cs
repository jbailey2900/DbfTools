using DbfTools.Structs;
using System.Runtime.InteropServices;

namespace DbfTools
{
    /// <summary>
    /// The parsed, validated result of a DBF file's prologue: its 32-byte header and its field
    /// descriptor block. Produced by <see cref="DbfPrologueReader.Read"/>.
    /// </summary>
    internal readonly struct DbfPrologue
    {
        internal DbfPrologue(DbfHeader header, List<FieldDescriptor> fields, long descriptorBlockStart, int descriptorSize)
        {
            Header = header;
            Fields = fields;
            DescriptorBlockStart = descriptorBlockStart;
            DescriptorSize = descriptorSize;
        }

        /// <summary>The marshalled 32-byte file header.</summary>
        public DbfHeader Header { get; }

        /// <summary>One descriptor per column, in on-disk order.</summary>
        public List<FieldDescriptor> Fields { get; }

        /// <summary>The file offset at which the field descriptor block begins.</summary>
        public long DescriptorBlockStart { get; }

        /// <summary>The on-disk size of a single field descriptor, in bytes.</summary>
        public int DescriptorSize { get; }

        /// <summary>
        /// The byte offset WITHIN THE FILE of the field descriptor at <paramref name="index"/>.
        /// </summary>
        /// <remarks>
        /// WR-03: DbfFormatException.Offset is documented as "the byte offset within the FILE at which
        /// the defect was detected", but the descriptor-related throw sites were passing
        /// <c>field.address</c> -- the descriptor's on-disk "field address" byte, which essentially
        /// every DBF writer (including this repo's own DbfFileBuilder) hardcodes to 0. Offset was
        /// therefore always 0 for those defects. An offset that reports a plausible-but-wrong number is
        /// worse than one that reports nothing: it sends someone hex-editing the wrong part of a file.
        /// </remarks>
        public long FieldDescriptorOffset(int index) => DescriptorBlockStart + ((long)index * DescriptorSize);

        /// <summary>
        /// The byte offset WITHIN THE FILE at which the record at <paramref name="recordIndex"/> begins.
        /// </summary>
        public long RecordOffset(int recordIndex) => Header.headerLen + ((long)recordIndex * Header.recordLen);
    }

    /// <summary>
    /// The single implementation of the DBF header + field-descriptor read and its structural
    /// validation, shared by ALL THREE readers (<see cref="DbfReader.ReadDbf{T}(string)"/>,
    /// <see cref="DbfReader.ReadDataTable(string)"/>, and <see cref="DbfFieldReader.ReadDbf"/>).
    /// </summary>
    /// <remarks>
    /// This prologue was previously triplicated verbatim -- comments and all -- across the three
    /// readers, which is the exact mechanism that let the readers drift apart from one another
    /// (a defect fixed in one copy stayed live in the other two). It lives here exactly once so a
    /// validation rule cannot be added to one reader and forgotten in the others. Do not inline it
    /// back into a caller.
    /// </remarks>
    internal static class DbfPrologueReader
    {
        /// <summary>
        /// Reads and validates the header and field descriptors, leaving <paramref name="br"/>'s
        /// underlying stream positioned at the first record (i.e. seeked to
        /// <c>header.headerLen</c>).
        /// </summary>
        /// <param name="br">A reader over the DBF file, positioned at byte 0.</param>
        /// <returns>The validated header and field descriptors.</returns>
        /// <exception cref="DbfFormatException">
        /// The bytes do not parse as a structurally valid DBF prologue.
        /// <see cref="DbfFormatException.Reason"/> identifies the specific defect.
        /// </exception>
        internal static DbfPrologue Read(BinaryReader br)
        {
            // Read the header into a buffer, and bounds-check its length BEFORE pinning/marshalling --
            // a short file returns fewer bytes than requested with no error, and marshalling would
            // then read past the end of the buffer (D-06a).
            int headerSize = Marshal.SizeOf<DbfHeader>();
            byte[] buffer = br.ReadBytes(headerSize);
            if (buffer.Length < headerSize)
            {
                throw new DbfFormatException(DbfFormatReason.FileTooShortForHeader, 0,
                    $"Expected {headerSize} bytes for the DBF header but only {buffer.Length} were available.");
            }

            // Marshal the header into a DbfHeader structure, using the generic overload (D-18) and
            // guaranteeing the pin handle is released even if the marshal throws (Pitfall 6).
            DbfHeader header;
            GCHandle handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            try
            {
                header = Marshal.PtrToStructure<DbfHeader>(handle.AddrOfPinnedObject());
            }
            finally
            {
                handle.Free();
            }

            // Both fields are signed 16-bit, so negative values are representable and would otherwise
            // reach the seek offset / allocation size unchecked (D-06c). Validate BEFORE the descriptor
            // loop and BEFORE the seek past the header.
            if (header.recordLen <= 0)
            {
                throw new DbfFormatException(DbfFormatReason.InvalidRecordLength, 0,
                    $"Header declares a record length of {header.recordLen}, which must be greater than zero.");
            }

            if (header.headerLen < 32)
            {
                throw new DbfFormatException(DbfFormatReason.InvalidHeaderLength, 0,
                    $"Header declares a header length of {header.headerLen}, which must be at least 32 bytes.");
            }

            // The THIRD signed header field, validated on the same grounds as the two above (WR-04).
            // numRecords is a signed Int32, so a negative value is representable on disk. Unchecked, it
            // makes `for (counter = 0; counter <= numRecords - 1; ...)` run ZERO times -- returning an
            // empty list / zero-row table with no error at all, indistinguishable from a legitimately
            // empty table. A silent wrong answer on a corrupt file is precisely what this parser's
            // hardening exists to eliminate.
            if (header.numRecords < 0)
            {
                throw new DbfFormatException(DbfFormatReason.InvalidRecordCount, 0,
                    $"Header declares a record count of {header.numRecords}, which must not be negative.");
            }

            // Read in all the field descriptors. Per the spec, 13 (0x0D) marks the end of the field
            // descriptors. Scan raw bytes on the underlying stream (not a decoded character peek) so
            // an end-of-stream condition is detected explicitly rather than looping forever (D-06b).
            int descriptorSize = Marshal.SizeOf<FieldDescriptor>();
            var fields = new List<FieldDescriptor>();
            long descriptorBlockStart = br.BaseStream.Position;

            while (true)
            {
                long descriptorOffset = br.BaseStream.Position;

                int nextByte = br.BaseStream.ReadByte();
                if (nextByte == -1)
                {
                    throw new DbfFormatException(DbfFormatReason.MissingFieldDescriptorTerminator, descriptorBlockStart,
                        "Reached end of file while scanning for the 0x0D field descriptor terminator.");
                }

                if (nextByte == 0x0D)
                {
                    break;
                }

                br.BaseStream.Seek(-1, SeekOrigin.Current);
                buffer = br.ReadBytes(descriptorSize);
                if (buffer.Length < descriptorSize)
                {
                    // NOT TruncatedRecordData: no record is involved here. This is a truncated field
                    // DESCRIPTOR, in the header's descriptor array (WR-14).
                    throw new DbfFormatException(DbfFormatReason.TruncatedFieldDescriptor, descriptorOffset,
                        $"Expected {descriptorSize} bytes for a field descriptor but only {buffer.Length} were available.");
                }

                handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                try
                {
                    fields.Add(Marshal.PtrToStructure<FieldDescriptor>(handle.AddrOfPinnedObject()));
                }
                finally
                {
                    handle.Free();
                }
            }

            // The parser knows exactly where the descriptor block ended; headerLen must be consistent
            // with it (WR-05). Without this, a file whose headerLen disagrees with its own descriptor
            // block -- e.g. headerLen == 32, which sails through the `>= 32` check above -- seeks BACK
            // INTO THE MIDDLE OF THE HEADER and reads every record from there, producing entirely
            // garbage values with no exception at all. That is the last silent-misparse hole in the
            // header.
            //
            // Deliberately `<`, not `!=`: a headerLen LARGER than the descriptor block end is legal
            // (Visual FoxPro appends a 263-byte backlink block after the 0x0D terminator, and the spec
            // permits trailing header slack generally). Over-strict equality here would refuse files
            // the library reads correctly today. A headerLen that is too LARGE is also already loud on
            // its own: it pushes the record reads past EOF, which the short-read check catches as
            // TruncatedRecordData. Only the too-SMALL direction can fail silently, so only it is
            // rejected here.
            long descriptorBlockEnd = br.BaseStream.Position;
            if (header.headerLen < descriptorBlockEnd)
            {
                throw new DbfFormatException(DbfFormatReason.InvalidHeaderLength, 0,
                    $"Header declares a header length of {header.headerLen} but its own field descriptor block does not end until byte {descriptorBlockEnd}.");
            }

            ValidateDescriptorsFitRecord(header, fields, descriptorBlockStart);

            // Skip past the end of the header.
            br.BaseStream.Seek(header.headerLen, SeekOrigin.Begin);

            return new DbfPrologue(header, fields, descriptorBlockStart, descriptorSize);
        }

        /// <summary>
        /// Cross-checks the field descriptors against the header's declared record length: the bytes
        /// the readers will actually consume per record must fit inside the record buffer.
        /// </summary>
        /// <remarks>
        /// This is the check that makes every per-field read inside a record buffer provably in-bounds,
        /// WITHOUT per-field bounds checks (D-07 stays honored). Without it, a descriptor claiming more
        /// bytes than <c>recordLen</c> holds drives the fixed-size reads (<c>ReadByte</c> for 'L',
        /// <c>ReadInt32</c> for 'T') off the end of the buffer, throwing a raw
        /// <see cref="EndOfStreamException"/> -- which derives from <see cref="IOException"/> and so
        /// voids the guarantee <see cref="DbfFormatException"/>'s own remarks make, that a format
        /// defect never surfaces as an <see cref="IOException"/> (CR-02).
        /// </remarks>
        private static void ValidateDescriptorsFitRecord(DbfHeader header, List<FieldDescriptor> fields, long descriptorBlockStart)
        {
            long declaredFieldBytes = 1; // the leading delete flag

            foreach (FieldDescriptor field in fields)
            {
                // 'D', 'T' and 'L' are read at FIXED widths by the parsers, NOT at field.fieldLen
                // (IN-06) -- so this sum must model what the readers actually consume, or it would
                // not prevent the very overrun it exists to prevent. Take the LARGER of the fixed
                // width and the declared fieldLen: DbfReader's unmapped-column path discards
                // fieldLen bytes regardless of type, so the larger of the two is the true upper
                // bound on consumption across all three readers. For a well-formed file the two are
                // equal and this is a no-op.
                int declaredLen = field.fieldLen;
                long consumed = field.fieldType switch
                {
                    'D' => Math.Max(8, declaredLen),
                    'T' => Math.Max(8, declaredLen),
                    'L' => Math.Max(1, declaredLen),
                    _ => declaredLen
                };

                declaredFieldBytes += consumed;
            }

            if (declaredFieldBytes > header.recordLen)
            {
                throw new DbfFormatException(DbfFormatReason.InvalidRecordLength, descriptorBlockStart,
                    $"Field descriptors declare {declaredFieldBytes} bytes per record but the header declares a record length of {header.recordLen}.");
            }
        }
    }
}
