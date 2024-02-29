using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using DbfToolsNet.Structs;

namespace DbfToolsNet
{
    public class DbfFieldReader
    {
        public Dictionary<string, long> MaxValues { get; private set; } = new Dictionary<string, long>();
        public Dictionary<string, long> MinValues { get; private set; } = new Dictionary<string, long>();

        public ArrayList ReadDbf(string dbfFile)
        {
            if (!File.Exists(dbfFile))
                return new ArrayList();

            BinaryReader br = null;
            BinaryReader recReader;
            var fields = new ArrayList();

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

                while ((13 != br.PeekChar()))
                {
                    buffer = br.ReadBytes(Marshal.SizeOf(typeof(FieldDescriptor)));
                    handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                    fields.Add((FieldDescriptor)Marshal.PtrToStructure(handle.AddrOfPinnedObject(), typeof(FieldDescriptor)));
                    handle.Free();
                }

                // Skip past the end of the header.
                ((FileStream)br.BaseStream).Seek(header.headerLen, SeekOrigin.Begin);

                for (int counter = 0; counter <= header.numRecords - 1; counter++)
                {
                    // First we'll read the entire record into a buffer and then read each field from the buffer
                    // This helps account for any extra space at the end of each record and probably performs better
                    buffer = br.ReadBytes(header.recordLen);
                    recReader = new BinaryReader(new MemoryStream(buffer));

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

                            default:
                                var obj = recReader.ReadBytes(field.fieldLen);
                                break;
                        }
                    }
                }
            }
            finally

            {
                if (br != null)
                    br.Close();
            }

            return fields;
        }

        private static bool IsNumber(string input)
        {
            return decimal.TryParse(input, out _);
        }
    }
}