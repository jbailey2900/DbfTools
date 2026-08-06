using System.Globalization;
using System.Reflection;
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
            return ReadDbfCore<T>(dbfFile, null);
        }

        /// <summary>
        /// Reads a DBF file exactly like <see cref="ReadDbf{T}(string)"/>, except <paramref name="encoding"/>
        /// decodes every 'C' field, overriding both the header's language-driver byte
        /// (<see cref="Structs.DbfHeader.language"/>) and the cp1252 fallback (ENC-02).
        /// </summary>
        /// <remarks>
        /// Intended audience: a file whose header honestly names a codepage this library does not ship
        /// (for example 852 or 1250). Without this overload such a file decodes as cp1252, which is
        /// plausible-looking and wrong for the bytes that differ from cp1252 -- deliberate (D-13-04),
        /// because the alternative (calling the BCL's codepage-lookup factory) succeeds on net48 and
        /// throws on net10.0, making the same file decode differently per runtime. A caller who knows
        /// the true codepage registers the provider in their OWN application and passes the resulting
        /// <see cref="Encoding"/> here.
        ///
        /// The one-argument <see cref="ReadDbf{T}(string)"/> overload is NOT deprecated by this one: it
        /// already auto-resolves from the header byte (falling back to cp1252) and remains the correct
        /// call for a caller who does not know the file's true codepage.
        /// </remarks>
        /// <param name="dbfFile">The path to the DBF file to read.</param>
        /// <param name="encoding">
        /// The encoding to decode every 'C' field with. Must not be <see langword="null"/> -- an
        /// explicit null carries no meaning the one-argument overload does not already serve more
        /// clearly, so it is rejected rather than treated as "no preference".
        /// </param>
        /// <returns>
        /// A list of <typeparamref name="T"/> instances, one per non-deleted record. A structurally
        /// valid file containing zero records returns an EMPTY list -- this is not an error and does
        /// not throw.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="encoding"/> is <see langword="null"/>. This is a native, unwrapped exception,
        /// thrown before any file I/O -- a null argument is a caller bug, not a file defect, so it must
        /// never become a <see cref="DbfFormatException"/> (D-14-03, D-14-04).
        /// </exception>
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
        public static List<T> ReadDbf<T>(string dbfFile, Encoding encoding) where T : new()
        {
            if (encoding == null)
            {
                throw new ArgumentNullException(nameof(encoding));
            }

            return ReadDbfCore<T>(dbfFile, encoding);
        }

        private static List<T> ReadDbfCore<T>(string dbfFile, Encoding? callerEncoding) where T : new()
        {
            var records = new List<T>();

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
            Encoding charEncoding = ResolveCharEncoding(callerEncoding, header);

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
                                // Parse as decimal FIRST regardless of the property type, then narrow
                                // (WR-02 -- the same fix D-11 applied to the DataTable path, which was
                                // never mirrored here). The gate above (IsNumber, backed by
                                // decimal.TryParse) accepts a decimal point, so "45.6" passes it; the
                                // old int.Parse/long.Parse then threw a raw, unwrapped FormatException
                                // on any 'N' column with a scale byte that a caller mapped to int or
                                // long -- a completely reasonable mapping when the model only cares
                                // about whole units. The parse must accept the same value set as its
                                // own gate.
                                decimal parsed = decimal.Parse(number, CultureInfo.InvariantCulture);

                                if (propertyType == typeof(decimal))
                                {
                                    property.SetValue(record, parsed);
                                }
                                else if (propertyType == typeof(int))
                                {
                                    // A genuinely too-wide value still throws OverflowException here --
                                    // that is the resolved, tested, INTENDED behavior (the defect is in
                                    // the caller's model class, not the file's bytes). The point of this
                                    // fix is that a merely FRACTIONAL value truncates instead of
                                    // crashing.
                                    property.SetValue(record, (int)parsed);
                                }
                                else if (propertyType == typeof(long))
                                {
                                    property.SetValue(record, (long)parsed);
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
                            // Trim(' '), NOT Trim(): 'C' fields are space-padded to their declared
                            // width, so ASCII 0x20 is the only character that is ever padding. The
                            // no-argument Trim() strips any UNICODE whitespace, and cp1252 0xA0 /
                            // cp437 0xFF / cp850 0xFF all decode to U+00A0 (NO-BREAK SPACE), which
                            // Char.IsWhiteSpace treats as trimmable -- so a genuine content byte at
                            // the string's edge was silently deleted. Under ASCII those bytes became
                            // '?' (not whitespace), so this only became reachable once codepage
                            // decoding landed. Both ends are still trimmed: narrowing the character
                            // set is the whole fix, and changing WHICH ends are trimmed would be a
                            // second, unrelated behaviour change.
                            string stringValue = charEncoding.GetString(recReader.ReadBytes(field.fieldLen))
                                .Trim(' ');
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
                                if (int.TryParse(year, NumberStyles.Integer, CultureInfo.InvariantCulture, out int iYear) &&
                                    int.TryParse(month, NumberStyles.Integer, CultureInfo.InvariantCulture, out int iMonth) &&
                                    int.TryParse(day, NumberStyles.Integer, CultureInfo.InvariantCulture, out int iDay))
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
                                if (double.TryParse(floatStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double floatValue))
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
                            // The 8 bytes are read unconditionally, regardless of property type, so the
                            // cursor always advances the full fixed width (IN-06) -- but the CONVERSION
                            // is done lazily, only when it will actually be used. Converting eagerly
                            // crashed on an unset (all-zero) timestamp even when the caller's model
                            // mapped the column to a string (CR-01).
                            long lDate = recReader.ReadInt32();
                            var lTime = recReader.ReadInt32() * 10000L;

                            if (propertyType == typeof(DateTime))
                            {
                                DateTime? tsValue = julianTimestampToDateTime(lDate, lTime);
                                if (tsValue.HasValue)
                                {
                                    property.SetValue(record, tsValue.Value, null);
                                }

                                // else: leave the property at default(DateTime), mirroring the 'D'
                                // arm's existing invalid-date behavior.
                            }

                            break;

                        default:
                            // A DECLARED property with an undecodable type byte consumes ZERO bytes and
                            // silently misaligns every field after it (Pin 4). This arm is reached only
                            // when a property is declared (the unmapped case already returned above),
                            // so throwing here is a signal about a bug in the caller's model class, not
                            // a change to the unmapped-column contract (D-08, D-09).
                            //
                            // A REAL file offset (WR-03). recReader.BaseStream.Position alone is a
                            // position within this record's own small MemoryStream -- it would report
                            // offsets like 4, which Offset's own docs ("the byte offset within the
                            // FILE") make a lie, and which would send someone hex-editing the header.
                            throw new DbfFormatException(DbfFormatReason.UnsupportedFieldType,
                                prologue.RecordOffset(counter) + recReader.BaseStream.Position,
                                $"Field '{field.fieldName}' has unsupported field type byte '{field.fieldType}' but a property is declared for it on '{typeof(T).Name}'.");
                    }
                }

                records.Add(record);
            }

            return records;
        }

        /// <summary>
        /// The numeric gate for 'N' and 'F' columns, shared by both readers in this partial class.
        /// </summary>
        /// <remarks>
        /// InvariantCulture is REQUIRED, not a preference (CR-03). A DBF numeric field is ASCII with a
        /// '.' decimal separator -- that is fixed by the FILE FORMAT, not by the culture of the machine
        /// doing the reading. Under a culture whose decimal separator is ',' (de-DE, fr-FR, most of the
        /// EU), NumberStyles.Number treats '.' as a GROUP separator, so "1234.56" parses to 123456 --
        /// silently multiplying the value by 100 with no exception. The gate must use the same culture
        /// as the parses it guards, or it lets exactly the values through that will then mis-parse.
        /// </remarks>
        private static bool IsNumber(string input)
        {
            return decimal.TryParse(input, NumberStyles.Number, CultureInfo.InvariantCulture, out _);
        }
    }
}
