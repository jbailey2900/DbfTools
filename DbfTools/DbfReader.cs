using System.Data;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using DbfTools.Structs;

namespace DbfTools
{
    /// <summary>
    /// Reads legacy dBASE/DBF files into strongly-typed objects or an ADO.NET <see cref="System.Data.DataTable"/>.
    /// This is the library's public entry point; the underlying header/field-descriptor structs and
    /// the schema/statistics reader are internal implementation detail.
    /// </summary>
    public partial class DbfReader
    {
        /// <summary>
        /// Reads a DBF file and maps each non-deleted record to a new instance of <typeparamref name="T"/>,
        /// matching DBF field names to public instance properties by name (case-insensitive).
        /// </summary>
        /// <typeparam name="T">
        /// The type to map each record to. Must have a public parameterless constructor. A DBF column
        /// with no matching property on <typeparamref name="T"/> is silently skipped (its bytes are
        /// still read, to keep the record cursor aligned for the fields that follow); a column that
        /// DOES match a declared property but whose field type byte the reader cannot decode throws.
        /// </typeparam>
        /// <param name="dbfFile">The path to the DBF file to read.</param>
        /// <returns>
        /// A list of <typeparamref name="T"/> instances, one per non-deleted record. A structurally
        /// valid file containing zero records returns an EMPTY list -- this is not an error and does
        /// not throw.
        /// </returns>
        /// <exception cref="FileNotFoundException">
        /// The file at <paramref name="dbfFile"/> does not exist. This is a native, unwrapped exception
        /// -- the parser never read a byte, so wrapping it in <see cref="DbfFormatException"/> would
        /// misrepresent what failed.
        /// </exception>
        /// <exception cref="DbfFormatException">
        /// The file was opened but its bytes do not parse as a structurally valid DBF file (for example,
        /// a truncated header, a missing field descriptor terminator, or a declared property whose
        /// column has an undecodable field type byte). <see cref="DbfFormatException.Reason"/> identifies
        /// which specific defect was detected.
        /// </exception>
        public static List<T> ReadDbf<T>(string dbfFile) where T : new()
        {
            var records = new List<T>();

            // A missing file throws its own native FileNotFoundException here, unwrapped (D-02/D-03):
            // the parser never looked at a byte, so a DbfFormatException would be lying about what
            // failed. No pre-check -- File.OpenRead does this natively.
            using var br = new BinaryReader(File.OpenRead(dbfFile));

            // Read the header into a buffer, and bounds-check its length BEFORE pinning/marshalling --
            // a short file returns fewer bytes than requested with no error, and marshalling would
            // then read past the end of the buffer (D-06a).
            int headerSize = Marshal.SizeOf<DbfHeader>();
            var buffer = br.ReadBytes(headerSize);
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
            var fields = new List<FieldDescriptor>();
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

                T record = new T();
                foreach (FieldDescriptor field in fields)
                {
                    PropertyInfo? property = typeof(T).GetProperty(field.fieldName,
                        BindingFlags.IgnoreCase | BindingFlags.Public | BindingFlags.Instance);
                    if (property == null)
                    {
                        // No matching property on T -- read and discard this column's bytes so the
                        // record cursor stays aligned for every field that follows (Defect B fix).
                        recReader.ReadBytes(field.fieldLen);
                        continue;
                    }

                    // Use reflection to get the property type
                    var propertyType = property.PropertyType;
                    switch (field.fieldType)
                    {
                        case 'N': // Number
                            var number = Encoding.ASCII.GetString(recReader.ReadBytes(field.fieldLen));
                            if (IsNumber(number))
                            {
                                // Determine the type and parse accordingly
                                if (propertyType == typeof(decimal))
                                {
                                    property.SetValue(record, decimal.Parse(number));
                                }
                                else if (propertyType == typeof(int))
                                {
                                    property.SetValue(record, int.Parse(number));
                                }
                                else if (propertyType == typeof(long))
                                {
                                    property.SetValue(record, long.Parse(number));
                                }
                                else
                                {
                                    // Handle other number types or throw an exception
                                }
                            }
                            else
                            {
                                // Set default value based on property type, or leave it as null
                                if (property.PropertyType == typeof(decimal))
                                {
                                    property.SetValue(record, 0M);
                                }
                                else if (property.PropertyType == typeof(int))
                                {
                                    property.SetValue(record, 0);
                                }
                                else if (property.PropertyType == typeof(long))
                                {
                                    property.SetValue(record, 0L);
                                }
                            }

                            break;

                        case 'C': // String
                            string stringValue = Encoding.ASCII.GetString(recReader.ReadBytes(field.fieldLen))
                                .Trim();
                            if (property != null && property.PropertyType == typeof(string))
                            {
                                property.SetValue(record, stringValue, null);
                            }

                            break;

                        case 'D': // Date (YYYYMMDD)
                            string year = Encoding.ASCII.GetString(recReader.ReadBytes(4));
                            string month = Encoding.ASCII.GetString(recReader.ReadBytes(2));
                            string day = Encoding.ASCII.GetString(recReader.ReadBytes(2));

                            if (property != null && property.PropertyType == typeof(DateTime))
                            {
                                if (int.TryParse(year, out int iYear) && int.TryParse(month, out int iMonth) &&
                                    int.TryParse(day, out int iDay))
                                {
                                    try
                                    {
                                        DateTime dateValue = new DateTime(iYear, iMonth, iDay);
                                        property.SetValue(record, dateValue, null);
                                    }
                                    catch (ArgumentOutOfRangeException)
                                    {
                                        // Handle invalid date
                                    }
                                }
                                else
                                {
                                    // Handle invalid date components
                                }
                            }

                            break;

                        case 'F': // Floating-point number
                            string floatStr = Encoding.ASCII.GetString(recReader.ReadBytes(field.fieldLen));

                            if (property != null && (property.PropertyType == typeof(float) ||
                                                     property.PropertyType == typeof(double)))
                            {
                                if (double.TryParse(floatStr, out double floatValue))
                                {
                                    property.SetValue(record, Convert.ChangeType(floatValue, property.PropertyType),
                                        null);
                                }
                                else
                                {
                                    property.SetValue(record, Convert.ChangeType(0.0, property.PropertyType), null);
                                }
                            }

                            break;

                        case 'L': // Boolean (Y/N)
                            byte boolByte = recReader.ReadByte();

                            if (property != null && property.PropertyType == typeof(bool))
                            {
                                bool boolValue = (boolByte == 'Y');
                                property.SetValue(record, boolValue, null);
                            }

                            break;

                        case 'T': // Timestamp, 8 bytes - two integers, first for date, second for time
                            // Date is the number of days since 01/01/4713 BC (Julian Days)
                            // Time is hours * 3600000L + minutes * 60000L + Seconds * 1000L (Milliseconds since midnight)
                            // Read unconditionally, regardless of property type, so the cursor always
                            // advances the full 8 bytes (mirrors DtDbfReader.cs:145-152).
                            long lDate = recReader.ReadInt32();
                            var lTime = recReader.ReadInt32() * 10000L;
                            var tsValue = julianToDateTime(lDate).AddTicks(lTime);

                            if (property != null && property.PropertyType == typeof(DateTime))
                            {
                                property.SetValue(record, tsValue, null);
                            }

                            break;

                        default:
                            // A DECLARED property with an undecodable type byte consumes ZERO bytes and
                            // silently misaligns every field after it (Pin 4). This arm is reached only
                            // when a property is declared (the unmapped case already returned above),
                            // so throwing here is a signal about a bug in the caller's model class, not
                            // a change to the unmapped-column contract (D-08, D-09).
                            throw new DbfFormatException(DbfFormatReason.UnsupportedFieldType,
                                recReader.BaseStream.Position,
                                $"Field '{field.fieldName}' has unsupported field type byte '{field.fieldType}' but a property is declared for it on '{typeof(T).Name}'.");
                    }
                }

                records.Add(record);
            }

            return records;
        }

        private static bool IsNumber(string input)
        {
            return decimal.TryParse(input, out _);
        }
    }
}
