using System.Collections;
using System.Data;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using DbfTools.Structs;

namespace DbfTools
{
    public partial class DbfReader
    {
        public static List<T> ReadDbf<T>(string dbfFile) where T : new()
        {
            var records = new List<T>();

            // If there isn't even a file, just return an empty DataTable
            if ((false == File.Exists(dbfFile)))
            {
                return records;
            }

            BinaryReader br = null;
            // Read the header into a buffer
            try
            {
                br = new BinaryReader(File.OpenRead(dbfFile));
                var buffer = br.ReadBytes(Marshal.SizeOf(typeof(DBFHeader)));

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
                    fields.Add((FieldDescriptor)Marshal.PtrToStructure(handle.AddrOfPinnedObject(),
                        typeof(FieldDescriptor)));
                    handle.Free();
                }

                //// Read in the first row of records, we need this to help determine column types below
                //((FileStream)br.BaseStream).Seek(header.headerLen + 1, SeekOrigin.Begin);
                //buffer = br.ReadBytes(header.recordLen);
                //recReader = new BinaryReader(new MemoryStream(buffer));

                // Skip past the end of the header.
                ((FileStream)br.BaseStream).Seek(header.headerLen, SeekOrigin.Begin);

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

                    T record = new T();
                    //int fieldIndex = 0;
                    foreach (FieldDescriptor field in fields)
                    {
                        PropertyInfo property = typeof(T).GetProperty(field.fieldName,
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
                        object value = null;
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
                        }
                    }

                    records.Add(record);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Broken: {ex.Message}");
            }
            finally
            {
                if (br != null) br.Close();
            }

            return records;
        }

        private static bool IsNumber(string input)
        {
            return decimal.TryParse(input, out _);
        }
    }
}