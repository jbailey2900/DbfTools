using DbfTools.Structs;
using System.Data;
using System.Globalization;
using System.Text;

namespace DbfTools
{
    public partial class DbfReader
    {
        /// <summary>
        /// Reads a DBF file into an ADO.NET <see cref="DataTable"/>, with one column per DBF field
        /// (every column is materialized -- there is no mapped/unmapped distinction here) and one row
        /// per non-deleted record. Column types are decided from each field's own declared type byte
        /// and scale, never by sampling record data.
        /// </summary>
        /// <param name="dbfFile">The path to the DBF file to read.</param>
        /// <returns>
        /// A <see cref="DataTable"/> whose <see cref="DataTable.TableName"/> is the file name without
        /// its extension. A structurally valid file containing zero records returns a table with the
        /// correct columns and ZERO rows -- this is not an error and does not throw.
        /// </returns>
        /// <exception cref="FileNotFoundException">
        /// The file at <paramref name="dbfFile"/> does not exist. This is a native, unwrapped exception
        /// -- the parser never read a byte, so wrapping it in <see cref="DbfFormatException"/> would
        /// misrepresent what failed.
        /// </exception>
        /// <exception cref="DbfFormatException">
        /// The file was opened but its bytes do not parse as a structurally valid DBF file (for example,
        /// a truncated header, a missing field descriptor terminator, or a field whose type byte the
        /// reader cannot decode). <see cref="DbfFormatException.Reason"/> identifies which specific
        /// defect was detected.
        /// </exception>
        public static DataTable ReadDataTable(string dbfFile)
        {
            return ReadDataTableCore(dbfFile, null);
        }

        /// <summary>
        /// Reads a DBF file exactly like <see cref="ReadDataTable(string)"/>, except <paramref name="encoding"/>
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
        /// The one-argument <see cref="ReadDataTable(string)"/> overload is NOT deprecated by this one:
        /// it already auto-resolves from the header byte (falling back to cp1252) and remains the
        /// correct call for a caller who does not know the file's true codepage.
        /// </remarks>
        /// <param name="dbfFile">The path to the DBF file to read.</param>
        /// <param name="encoding">
        /// The encoding to decode every 'C' field with. Must not be <see langword="null"/> -- an
        /// explicit null carries no meaning the one-argument overload does not already serve more
        /// clearly, so it is rejected rather than treated as "no preference".
        /// </param>
        /// <returns>
        /// A <see cref="DataTable"/> whose <see cref="DataTable.TableName"/> is the file name without
        /// its extension. A structurally valid file containing zero records returns a table with the
        /// correct columns and ZERO rows -- this is not an error and does not throw.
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
        /// a truncated header, a missing field descriptor terminator, or a field whose type byte the
        /// reader cannot decode). <see cref="DbfFormatException.Reason"/> identifies which specific
        /// defect was detected.
        /// </exception>
        public static DataTable ReadDataTable(string dbfFile, Encoding encoding)
        {
            if (encoding == null)
            {
                throw new ArgumentNullException(nameof(encoding));
            }

            return ReadDataTableCore(dbfFile, encoding);
        }

        private static DataTable ReadDataTableCore(string dbfFile, Encoding? callerEncoding)
        {
            var dt = new DataTable();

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

            // Create the columns in our new DataTable. Column types are decided ONLY from the
            // format's own declared scale byte (field.count) -- never from sampled record text.
            // This loop must touch zero record bytes: that property is what makes plan 04's
            // short-read bounds check safe for a zero-record file (RESEARCH.md Pitfall 5).
            //
            // The switch is expressed so `col` is definitely assigned on every path that reaches
            // dt.Columns.Add: a declared-but-undecodable type byte throws instead of leaving the
            // local null or holding the previous column's already-table-owned instance (T-02-14).
            for (int fieldOrdinal = 0; fieldOrdinal < fields.Count; fieldOrdinal++)
            {
                FieldDescriptor field = fields[fieldOrdinal];

                // A REAL file offset, not field.address (WR-03). field.address is the descriptor's
                // on-disk "field address" byte, which essentially every DBF writer hardcodes to 0 --
                // so Offset was always 0 for every defect reported from this loop.
                long fieldOffset = prologue.FieldDescriptorOffset(fieldOrdinal);

                // Validate the column NAME before handing it to DataTable (WR-08). A DBF with a blank
                // column name, or with two columns of the same name -- both of which occur in real DBF
                // files in the wild -- made dt.Columns.Add() throw a raw DuplicateNameException /
                // ArgumentException: undocumented, unwrapped, and not a DbfFormatException, so a caller
                // who followed the XML docs would not be catching it.
                if (string.IsNullOrWhiteSpace(field.fieldName))
                {
                    throw new DbfFormatException(DbfFormatReason.DuplicateFieldName, fieldOffset,
                        "A field descriptor declares a blank column name.");
                }

                if (dt.Columns.Contains(field.fieldName))
                {
                    throw new DbfFormatException(DbfFormatReason.DuplicateFieldName, fieldOffset,
                        $"Field '{field.fieldName}' is declared more than once; a DataTable cannot represent duplicate column names.");
                }

                DataColumn col = field.fieldType switch
                {
                    'N' => field.count > 0
                        ? new DataColumn(field.fieldName, typeof(decimal))
                        : new DataColumn(field.fieldName, typeof(long)),
                    'C' => new DataColumn(field.fieldName, typeof(string)),
                    'T' => new DataColumn(field.fieldName, typeof(DateTime)),
                    'D' => new DataColumn(field.fieldName, typeof(DateTime)),
                    'L' => new DataColumn(field.fieldName, typeof(bool)),
                    'F' => new DataColumn(field.fieldName, typeof(Double)),
                    _ => throw new DbfFormatException(DbfFormatReason.UnsupportedFieldType, fieldOffset,
                        $"Field '{field.fieldName}' has unsupported field type byte '{field.fieldType}'.")
                };
                dt.Columns.Add(col);
            }

            // Read in all the records. The stream is already positioned at the first record: the
            // shared prologue seeks past the header before returning.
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

                // Loop through each field in a record
                var fieldIndex = 0;
                var row = dt.NewRow();
                foreach (FieldDescriptor field in fields)
                {
                    string number;
                    switch (field.fieldType)
                    {
                        case 'N':  // Number
                            // If you port this to .NET 2.0, use the Decimal.TryParse method
                            number = Encoding.ASCII.GetString(recReader.ReadBytes(field.fieldLen));
                            if (IsNumber(number))
                            {
                                // Parse as decimal first regardless of scale, then convert to the
                                // declared type: the gate (IsNumber, backed by decimal.TryParse)
                                // accepts a decimal point even for a zero-scale column, so the parse
                                // must accept the same value set or it throws a raw unwrapped
                                // conversion exception on any record carrying that mismatch (D-11).
                                decimal parsed = decimal.Parse(number, CultureInfo.InvariantCulture);

                                if (field.count > 0)
                                {
                                    row[fieldIndex] = parsed;
                                }
                                else if (parsed >= long.MinValue && parsed <= long.MaxValue)
                                {
                                    row[fieldIndex] = (long)parsed;
                                }
                                else
                                {
                                    // The value is a legal 'N' field (an 'N' of fieldLen 20 is legal and
                                    // holds values beyond long.MaxValue) that passed the decimal gate,
                                    // but does not fit the `long` column type this reader chose for a
                                    // zero-scale column. The unguarded cast threw a raw, unwrapped
                                    // OverflowException here (WR-08).
                                    //
                                    // The file is NOT malformed, so throwing DbfFormatException would be
                                    // a false diagnosis; DBNull is this path's established no-value
                                    // convention (see the 'D' and 'T' arms). NOTE the tradeoff: the
                                    // value is dropped rather than reported. Widening the column would
                                    // require typing it from sampled record data, which D-10 removed on
                                    // purpose.
                                    row[fieldIndex] = DBNull.Value;
                                }
                            }
                            else
                                row[fieldIndex] = 0;

                            break;

                        case 'C': // String
                            row[fieldIndex] = charEncoding.GetString(recReader.ReadBytes(field.fieldLen));
                            break;

                        case 'D': // Date (YYYYMMDD)
                            var year = Encoding.ASCII.GetString(recReader.ReadBytes(4));
                            var month = Encoding.ASCII.GetString(recReader.ReadBytes(2));
                            var day = Encoding.ASCII.GetString(recReader.ReadBytes(2));
                            row[fieldIndex] = System.DBNull.Value;
                            try
                            {
                                if (IsNumber(year) && IsNumber(month) && IsNumber(day))
                                {
                                    if ((Int32.Parse(year, CultureInfo.InvariantCulture) > 1900))
                                    {
                                        row[fieldIndex] = new DateTime(
                                            Int32.Parse(year, CultureInfo.InvariantCulture),
                                            Int32.Parse(month, CultureInfo.InvariantCulture),
                                            Int32.Parse(day, CultureInfo.InvariantCulture));
                                    }
                                }
                            }
                            catch
                            { }

                            break;

                        case 'T': // Timestamp, 8 bytes - two integers, first for date, second for time

                            // Date is the number of days since 01/01/4713 BC (Julian Days)
                            // Time is hours * 3600000L + minutes * 60000L + Seconds * 1000L (Milliseconds since midnight)
                            // Always 8 bytes, regardless of the descriptor's declared fieldLen (IN-06).
                            long lDate = recReader.ReadInt32();
                            var lTime = recReader.ReadInt32() * 10000L;

                            // An unset (all-zero) or out-of-range timestamp yields no DateTime. Fall
                            // back to DBNull, matching the 'D' arm's existing no-value convention,
                            // rather than throwing ArgumentOutOfRangeException (CR-01).
                            DateTime? timestamp = julianTimestampToDateTime(lDate, lTime);
                            row[fieldIndex] = timestamp.HasValue ? (object)timestamp.Value : DBNull.Value;
                            break;

                        case 'L': // Boolean (Y/N)
                            if ('Y' == recReader.ReadByte())
                            {
                                row[fieldIndex] = true;
                            }
                            else
                            {
                                row[fieldIndex] = false;
                            }

                            break;

                        case 'F':
                            number = Encoding.ASCII.GetString(recReader.ReadBytes(field.fieldLen));
                            if (IsNumber(number))
                            {
                                row[fieldIndex] = double.Parse(number, CultureInfo.InvariantCulture);
                            }
                            else
                            {
                                row[fieldIndex] = 0.0F;
                            }
                            break;

                        default:
                            // Unreachable in practice -- the column-building loop above throws on
                            // this same undecodable type byte before any record is ever read. Left
                            // as an honest throwing arm rather than a silent fall-through, matching
                            // the column-building switch's contract (T-02-14).
                            throw new DbfFormatException(DbfFormatReason.UnsupportedFieldType,
                                prologue.RecordOffset(counter) + recReader.BaseStream.Position,
                                $"Field '{field.fieldName}' has unsupported field type byte '{field.fieldType}'.");
                    }
                    fieldIndex++;
                }

                recReader.Close();
                dt.Rows.Add(row);
            }

            dt.TableName = Path.GetFileNameWithoutExtension(dbfFile);
            return dt;
        }

        /// <summary>
        /// Converts a 'T' field's two raw little-endian Int32s -- a Julian day number and a
        /// milliseconds-since-midnight count already scaled to ticks -- into a <see cref="DateTime"/>,
        /// or <c>null</c> if they do not denote a representable date and time.
        /// </summary>
        /// <remarks>
        /// TOTAL BY DESIGN (CR-01). A 'T' column that has never been written is 8 ZERO bytes. That is
        /// not corruption -- it is what an unset timestamp looks like on disk, and it is exactly what a
        /// real Aloha table contains. Julian day 0 evaluates to the year -4713, which
        /// <see cref="DateTime"/> cannot represent, so the old unguarded
        /// <c>new DateTime(y, m, d)</c> threw ArgumentOutOfRangeException -- an exception neither
        /// documented on the public readers nor catchable by a caller who followed their XML docs.
        /// Returning null instead lets each reader apply its own no-value convention (DBNull for the
        /// DataTable path, an unassigned property for the generic path).
        /// </remarks>
        private static DateTime? julianTimestampToDateTime(long lJDN, long ticksSinceMidnight)
        {
            DateTime? date = julianToDateTime(lJDN);
            if (!date.HasValue)
            {
                return null;
            }

            // A garbage/unset time component must not push a valid date out of range either.
            if (ticksSinceMidnight < 0)
            {
                return null;
            }

            long ticks = date.Value.Ticks + ticksSinceMidnight;
            if (ticks > DateTime.MaxValue.Ticks)
            {
                return null;
            }

            return new DateTime(ticks);
        }

        /// <summary>
        /// Converts a Julian day number to a <see cref="DateTime"/>, or <c>null</c> when it falls
        /// outside the range <see cref="DateTime"/> can represent (see
        /// <see cref="julianTimestampToDateTime"/> for why this must not throw).
        /// </summary>
        private static DateTime? julianToDateTime(long lJDN)
        {
            // 0 == an unset 'T' field (8 zero bytes); negatives are garbage. Neither is a DateTime.
            // Bail before the arithmetic rather than letting it produce a year of -4713.
            if (lJDN <= 0)
            {
                return null;
            }

            double p = Convert.ToDouble(lJDN);
            double s1 = p + 68569;
            double n = Math.Floor(4 * s1 / 146097);
            double s2 = s1 - Math.Floor((146097 * n + 3) / 4);
            double i = Math.Floor(4000 * (s2 + 1) / 1461001);
            double s3 = s2 - Math.Floor(1461 * i / 4) + 31;
            double q = Math.Floor(80 * s3 / 2447);
            double d = s3 - Math.Floor(2447 * q / 80);
            double s4 = Math.Floor(q / 11);
            double m = q + 2 - 12 * s4;
            double j = 100 * (n - 49) + i + s4;

            // Range-guard every component BEFORE Convert.ToInt32 (which itself throws OverflowException
            // on a large garbage day number) and before the DateTime constructor.
            if (j < 1 || j > 9999 || m < 1 || m > 12 || d < 1 || d > 31)
            {
                return null;
            }

            return new DateTime(Convert.ToInt32(j), Convert.ToInt32(m), Convert.ToInt32(d));
        }
    }
}
