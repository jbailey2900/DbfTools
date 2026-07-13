using DbfTools.Structs;
using System.Collections;
using System.Data;
using System.Runtime.InteropServices;
using System.Text;

namespace DbfTools
{
    public partial class DbfReader
    {
        public static DataTable ReadDataTable(string dbfFile)
        {
            var dt = new DataTable();

            // If there isn't even a file, just return an empty DataTable
            if ((false == File.Exists(dbfFile)))
            {
                return dt;
            }

            BinaryReader br = null;
            try
            {
                // Read the header into a buffer
                br = new BinaryReader(File.OpenRead(dbfFile));
                byte[] buffer = br.ReadBytes(Marshal.SizeOf(typeof(DBFHeader)));

                // Marshall the header into a DBFHeader structure
                GCHandle handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                var header = (DBFHeader)Marshal.PtrToStructure(handle.AddrOfPinnedObject(), typeof(DBFHeader));
                handle.Free();

                // Read in all the field descriptors. Per the spec, 13 (0D) marks the end of the field descriptors
                var fields = new ArrayList();
                while ((13 != br.PeekChar()))
                {
                    buffer = br.ReadBytes(Marshal.SizeOf(typeof(FieldDescriptor)));
                    handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                    fields.Add((FieldDescriptor)Marshal.PtrToStructure(handle.AddrOfPinnedObject(), typeof(FieldDescriptor)));
                    handle.Free();
                }

                // Create the columns in our new DataTable. Column types are decided ONLY from the
                // format's own declared scale byte (field.count) -- never from sampled record text.
                // This loop must touch zero record bytes: that property is what makes plan 04's
                // short-read bounds check safe for a zero-record file (RESEARCH.md Pitfall 5).
                DataColumn col = null;
                foreach (FieldDescriptor field in fields)
                {
                    switch (field.fieldType)
                    {
                        case 'N':
                            col = field.count > 0
                                ? new DataColumn(field.fieldName, typeof(decimal))
                                : new DataColumn(field.fieldName, typeof(long));
                            break;

                        case 'C':
                            col = new DataColumn(field.fieldName, typeof(string));
                            break;

                        case 'T':
                            col = new DataColumn(field.fieldName, typeof(DateTime));
                            break;

                        case 'D':
                            col = new DataColumn(field.fieldName, typeof(DateTime));
                            break;

                        case 'L':
                            col = new DataColumn(field.fieldName, typeof(bool));
                            break;

                        case 'F':
                            col = new DataColumn(field.fieldName, typeof(Double));
                            break;
                    }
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
                        }
                        fieldIndex++;
                    }

                    recReader.Close();
                    dt.Rows.Add(row);
                }
            }
            catch (Exception)
            {
                throw;
            }
            finally
            {
                if (null != br)
                {
                    br.Close();
                }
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