using DbfTools.Structs;
using System.Globalization;
using System.Text;

namespace DbfTools
{
    internal class DbfFieldReader
    {
        public Dictionary<string, long> MaxValues { get; private set; } = new Dictionary<string, long>();
        public Dictionary<string, long> MinValues { get; private set; } = new Dictionary<string, long>();

        public List<FieldDescriptor> ReadDbf(string dbfFile)
        {
            // Reset the statistics before every read (WR-07). Without this, calling ReadDbf() twice on
            // the same instance -- for two DIFFERENT files -- silently MERGES the two files' min/max
            // statistics under whatever field names happen to collide, and the caller gets a number
            // that describes neither file. Callers happen to construct a fresh instance per file
            // today, and DbfFieldReaderTests documents the hazard in a comment; but documenting a
            // footgun is not the same as removing it.
            MaxValues.Clear();
            MinValues.Clear();

            // A missing file throws its own native FileNotFoundException here, unwrapped (D-02/D-03):
            // the parser never looked at a byte, so a DbfFormatException would be lying about what
            // failed. No pre-check -- File.OpenRead does this natively.
            using var br = new BinaryReader(File.OpenRead(dbfFile));

            // Header + field descriptors + structural validation + seek to the first record, read by
            // the ONE shared implementation all three readers call (see DbfPrologue.cs). Do not
            // re-inline this: a validation rule added here must not be able to skip the other readers.
            DbfPrologue prologue = DbfPrologueReader.Read(br);
            DbfHeader header = prologue.Header;
            List<FieldDescriptor> fields = prologue.Fields;

            for (int counter = 0; counter <= header.numRecords - 1; counter++)
            {
                // First we'll read the entire record into a buffer and then read each field from the buffer
                // This helps account for any extra space at the end of each record and probably performs better
                byte[] buffer = br.ReadBytes(header.recordLen);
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
                //
                // ReadByte, NOT ReadChar (WR-01): BinaryReader defaults to UTF-8, and ReadChar feeds
                // bytes to the UTF-8 decoder UNTIL A CHAR IS PRODUCED -- so a flag byte in the range
                // 0xC2-0xF4 would consume 2 to 4 bytes instead of 1, silently shifting every field in
                // the record. The flag is a fixed 1-byte field by spec; read exactly one byte.
                if (recReader.ReadByte() == 0x2A)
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

                                if (long.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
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

        /// <summary>
        /// InvariantCulture is REQUIRED (CR-03) -- see DbfReader.IsNumber for the full rationale. DBF
        /// numeric fields are ASCII with a '.' decimal separator, fixed by the file format; parsing
        /// them under the reading machine's culture silently mis-parses on any locale that uses ','.
        /// </summary>
        private static bool IsNumber(string input)
        {
            return decimal.TryParse(input, NumberStyles.Number, CultureInfo.InvariantCulture, out _);
        }
    }
}
