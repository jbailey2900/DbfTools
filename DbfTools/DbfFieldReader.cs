using DbfTools.Structs;
using System.Runtime.InteropServices;
using System.Text;

namespace DbfTools
{
    internal class DbfFieldReader
    {
        public Dictionary<string, long> MaxValues { get; private set; } = new Dictionary<string, long>();
        public Dictionary<string, long> MinValues { get; private set; } = new Dictionary<string, long>();

        public List<FieldDescriptor> ReadDbf(string dbfFile)
        {
            // A missing file throws its own native FileNotFoundException here, unwrapped (D-02/D-03):
            // the parser never looked at a byte, so a DbfFormatException would be lying about what
            // failed. No pre-check -- File.OpenRead does this natively.
            using var br = new BinaryReader(File.OpenRead(dbfFile));

            var fields = new List<FieldDescriptor>();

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

            // Read in all the field descriptors. Per the spec, 13 (0x0D) marks the end of the field
            // descriptors. Scan raw bytes on the underlying stream (not a decoded character peek) so
            // an end-of-stream condition is detected explicitly rather than looping forever (D-06b).
            int descriptorSize = Marshal.SizeOf<FieldDescriptor>();
            long descriptorBlockStart = br.BaseStream.Position;

            while (true)
            {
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
                    throw new DbfFormatException(DbfFormatReason.TruncatedRecordData, br.BaseStream.Position,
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

            // Skip past the end of the header.
            ((FileStream)br.BaseStream).Seek(header.headerLen, SeekOrigin.Begin);

            for (int counter = 0; counter <= header.numRecords - 1; counter++)
            {
                // First we'll read the entire record into a buffer and then read each field from the buffer
                // This helps account for any extra space at the end of each record and probably performs better
                buffer = br.ReadBytes(header.recordLen);
                if (buffer.Length < header.recordLen)
                {
                    // Catches a truncated file (D-06e). Scoped INSIDE the numRecords-gated loop only:
                    // for a zero-record file this loop body never executes, so a valid empty table
                    // still returns without throwing (ROADMAP criterion #2).
                    throw new DbfFormatException(DbfFormatReason.TruncatedRecordData, br.BaseStream.Position,
                        $"Expected {header.recordLen} bytes for record {counter} but only {buffer.Length} were available.");
                }

                var recReader = new BinaryReader(new MemoryStream(buffer));

                // All dbf field records begin with a deleted flag field. Deleted - 0x2A (asterisk) else 0x20 (space)
                if (recReader.ReadChar() == '*')
                {
                    continue;
                }

                foreach (FieldDescriptor field in fields)
                {
                    // Use reflection to get the property type
                    switch (field.fieldType)
                    {
                        case 'N': // Number
                            var number = Encoding.ASCII.GetString(recReader.ReadBytes(field.fieldLen));
                            if (IsNumber(number))
                            {
                                if (field.count != 0) continue;

                                if (long.TryParse(number, out var value))
                                {
                                    if (!MaxValues.ContainsKey(field.fieldName) || value > MaxValues[field.fieldName])
                                    {
                                        MaxValues[field.fieldName] = value;
                                    }

                                    if (!MinValues.ContainsKey(field.fieldName) || value < MinValues[field.fieldName])
                                    {
                                        MinValues[field.fieldName] = value;
                                    }
                                }
                            }
                            break;

                        // DELIBERATE DIVERGENCE from DbfReader.cs's throwing default: arm (D-09): this
                        // class has no notion of a "declared property" -- it exists to analyze schema
                        // and statistics over EVERY field in the file, mapped or not. Throwing here for
                        // an unsupported type byte (e.g. Memo) would make it impossible to analyze any
                        // real Aloha table containing a column type this parser does not decode. This
                        // arm stays a silent read-and-discard on purpose; do not "harmonize" it with the
                        // generic reader's throw.
                        default:
                            var obj = recReader.ReadBytes(field.fieldLen);
                            break;
                    }
                }
            }

            return fields;
        }

        private static bool IsNumber(string input)
        {
            return decimal.TryParse(input, out _);
        }
    }
}
