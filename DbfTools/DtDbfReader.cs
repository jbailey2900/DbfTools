using DbfTools.Structs;
using System.Data;
using System.Runtime.InteropServices;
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
            var dt = new DataTable();

            // A missing file throws its own native FileNotFoundException here, unwrapped (D-02/D-03):
            // the parser never looked at a byte, so a DbfFormatException would be lying about what
            // failed. No pre-check -- File.OpenRead does this natively.
            using var br = new BinaryReader(File.OpenRead(dbfFile));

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

            // Create the columns in our new DataTable. Column types are decided ONLY from the
            // format's own declared scale byte (field.count) -- never from sampled record text.
            // This loop must touch zero record bytes: that property is what makes plan 04's
            // short-read bounds check safe for a zero-record file (RESEARCH.md Pitfall 5).
            //
            // The switch is expressed so `col` is definitely assigned on every path that reaches
            // dt.Columns.Add: a declared-but-undecodable type byte throws instead of leaving the
            // local null or holding the previous column's already-table-owned instance (T-02-14).
            foreach (FieldDescriptor field in fields)
            {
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
                    _ => throw new DbfFormatException(DbfFormatReason.UnsupportedFieldType, field.address,
                        $"Field '{field.fieldName}' has unsupported field type byte '{field.fieldType}'.")
                };
                dt.Columns.Add(col);
            }

            // Skip past the end of the header.
            ((FileStream)br.BaseStream).Seek(header.headerLen, SeekOrigin.Begin);

            // Read in all the records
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
                                decimal parsed = decimal.Parse(number);
                                row[fieldIndex] = field.count > 0 ? parsed : (long)parsed;
                            }
                            else
                                row[fieldIndex] = 0;

                            break;

                        case 'C': // String
                            row[fieldIndex] = Encoding.ASCII.GetString(recReader.ReadBytes(field.fieldLen));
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
                                    if ((Int32.Parse(year) > 1900))
                                    {
                                        row[fieldIndex] = new DateTime(Int32.Parse(year), Int32.Parse(month), Int32.Parse(day));
                                    }
                                }
                            }
                            catch
                            { }

                            break;

                        case 'T': // Timestamp, 8 bytes - two integers, first for date, second for time

                            // Date is the number of days since 01/01/4713 BC (Julian Days)
                            // Time is hours * 3600000L + minutes * 60000L + Seconds * 1000L (Milliseconds since midnight)
                            long lDate = recReader.ReadInt32();
                            var lTime = recReader.ReadInt32() * 10000L;
                            row[fieldIndex] = julianToDateTime(lDate).AddTicks(lTime);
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
                                row[fieldIndex] = double.Parse(number);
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
                                field.address,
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

        private static DateTime julianToDateTime(long lJDN)
        {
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
            return new DateTime(Convert.ToInt32(j), Convert.ToInt32(m), Convert.ToInt32(d));
        }
    }
}
