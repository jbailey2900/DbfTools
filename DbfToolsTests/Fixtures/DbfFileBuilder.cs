using System.Globalization;
using System.Text;

namespace DbfToolsTests.Fixtures
{
    /// <summary>
    /// Fluent in-memory byte emitter for synthetic DBF fixtures (TEST-01).
    ///
    /// D-03 circularity rule: this builder must NEVER reference or reuse any type or method from
    /// DbfTools' parsing code (DbfReader/DtDbfReader/DbfFieldReader). It is proven correct exactly
    /// once, in DbfFileBuilderTests, against the independent hand-authored KnownGoodBytes oracle --
    /// not against itself and not against the parser it exists to validate.
    ///
    /// DbfTools.Structs types may be referenced by TESTS for Marshal.SizeOf assertions only; this
    /// builder emits raw bytes directly and does not use the structs at all.
    /// </summary>
    internal sealed class DbfFileBuilder
    {
        private const int HeaderSize = 32;
        private const int DescriptorSize = 32;

        private sealed class FieldSpec
        {
            public string Name { get; set; } = string.Empty;
            public char Type { get; set; }
            public byte Len { get; set; }
            public byte DecimalCount { get; set; }
        }

        private readonly List<FieldSpec> _fields = new();
        private readonly List<(bool Deleted, object[] Values)> _records = new();

        private byte _version = 0x03;
        private byte _updateYear = 0x00;
        private byte _updateMonth = 0x01;
        private byte _updateDay = 0x01;
        private byte _language = 0x00;

        private short? _headerLenOverride;
        private short? _recordLenOverride;
        private int? _numRecordsOverride;

        public DbfFileBuilder WithVersion(byte version)
        {
            _version = version;
            return this;
        }

        public DbfFileBuilder WithLanguage(byte language)
        {
            _language = language;
            return this;
        }

        public DbfFileBuilder WithUpdateDate(byte year, byte month, byte day)
        {
            _updateYear = year;
            _updateMonth = month;
            _updateDay = day;
            return this;
        }

        public DbfFileBuilder WithField(string name, char type, byte len, byte decimalCount = 0)
        {
            if (string.IsNullOrEmpty(name) || Encoding.ASCII.GetByteCount(name) > 11)
            {
                throw new ArgumentException("Field name must be 1-11 ASCII bytes.", nameof(name));
            }

            _fields.Add(new FieldSpec { Name = name, Type = type, Len = len, DecimalCount = decimalCount });
            return this;
        }

        public DbfFileBuilder WithRecord(bool deleted, params object[] values)
        {
            _records.Add((deleted, values));
            return this;
        }

        /// <summary>Escape hatch (D-03a): force a WRONG headerLen instead of the computed value.</summary>
        public DbfFileBuilder OverrideHeaderLen(short value)
        {
            _headerLenOverride = value;
            return this;
        }

        /// <summary>Escape hatch (D-03a): force a WRONG recordLen instead of the computed value.</summary>
        public DbfFileBuilder OverrideRecordLen(short value)
        {
            _recordLenOverride = value;
            return this;
        }

        /// <summary>Escape hatch (D-03a): force a WRONG numRecords instead of the actual record count.</summary>
        public DbfFileBuilder OverrideNumRecords(int value)
        {
            _numRecordsOverride = value;
            return this;
        }

        public byte[] Build()
        {
            int computedHeaderLen = HeaderSize + (DescriptorSize * _fields.Count) + 1;
            int computedRecordLen = 1 + _fields.Sum(f => (int)f.Len);

            short headerLen = _headerLenOverride ?? (short)computedHeaderLen;
            short recordLen = _recordLenOverride ?? (short)computedRecordLen;
            int numRecords = _numRecordsOverride ?? _records.Count;

            using var ms = new MemoryStream();

            // --- 32-byte header ---
            ms.WriteByte(_version);
            ms.WriteByte(_updateYear);
            ms.WriteByte(_updateMonth);
            ms.WriteByte(_updateDay);
            WriteInt32LE(ms, numRecords);
            WriteInt16LE(ms, headerLen);
            WriteInt16LE(ms, recordLen);
            WriteInt16LE(ms, 0);   // reserved1
            ms.WriteByte(0);       // incompleteTrans
            ms.WriteByte(0);       // encryptionFlag
            WriteInt32LE(ms, 0);   // reserved2
            WriteZeros(ms, 8);     // reserved3 (Int64)
            ms.WriteByte(0);       // MDX
            ms.WriteByte(_language);
            WriteInt16LE(ms, 0);   // reserved4

            // --- field descriptors (32 bytes each) ---
            foreach (var field in _fields)
            {
                WriteFieldDescriptor(ms, field);
            }

            // --- terminator ---
            ms.WriteByte(0x0D);

            // --- records (fixed stride, no delimiters) ---
            foreach (var (deleted, values) in _records)
            {
                ms.WriteByte(deleted ? (byte)0x2A : (byte)0x20);
                for (int i = 0; i < _fields.Count; i++)
                {
                    object? value = i < values.Length ? values[i] : null;
                    byte[] encoded = EncodeField(_fields[i], value);
                    ms.Write(encoded, 0, encoded.Length);
                }
            }

            // --- EOF marker ---
            ms.WriteByte(0x1A);

            return ms.ToArray();
        }

        /// <summary>
        /// Writes Build()'s output to a temp file and returns the path. SECURITY (T-01-02): the
        /// filename is ALWAYS generated internally from Path.GetTempPath() + Guid.NewGuid() -- it
        /// never accepts a caller-supplied path or filename fragment. Callers must delete the file
        /// in a finally/[TestCleanup].
        /// </summary>
        public string BuildToTempFile() => WriteToTempFile(Build());

        /// <summary>
        /// Writes already-built bytes (e.g. post-mutation via FlipByte) to a temp file. Same
        /// GUID-temp-path rule as BuildToTempFile -- never accepts a caller-supplied filename.
        /// </summary>
        public static string WriteToTempFile(byte[] bytes)
        {
            string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.dbf");
            File.WriteAllBytes(path, bytes);
            return path;
        }

        /// <summary>
        /// Post-Build() corruption hatch (D-04): returns a MUTATED CLONE with one byte flipped.
        /// The source array is never modified.
        /// </summary>
        public static byte[] FlipByte(byte[] source, int index, byte newValue)
        {
            var copy = (byte[])source.Clone();
            copy[index] = newValue;
            return copy;
        }

        /// <summary>
        /// Test-helper-only inverse of DtDbfReader.julianToDateTime (Pitfall 6). This is fixture
        /// generation, not parsing, so it does not violate the D-03 circularity rule.
        /// </summary>
        internal static int ToJulianDayNumber(int year, int month, int day)
        {
            int a = (14 - month) / 12;
            int y = year + 4800 - a;
            int m = month + (12 * a) - 3;
            return day + ((153 * m + 2) / 5) + (365 * y) + (y / 4) - (y / 100) + (y / 400) - 32045;
        }

        private static void WriteFieldDescriptor(Stream stream, FieldSpec field)
        {
            var nameBytes = new byte[11];
            byte[] encodedName = Encoding.ASCII.GetBytes(field.Name);
            Array.Copy(encodedName, nameBytes, encodedName.Length);
            stream.Write(nameBytes, 0, nameBytes.Length);

            stream.WriteByte((byte)field.Type);
            WriteInt32LE(stream, 0);   // address (unused on disk)
            stream.WriteByte(field.Len);
            stream.WriteByte(field.DecimalCount);
            WriteInt16LE(stream, 0);   // reserved1
            stream.WriteByte(0);       // workArea
            WriteInt16LE(stream, 0);   // reserved2
            stream.WriteByte(0);       // flag
            WriteZeros(stream, 7);     // reserved3
            stream.WriteByte(0);       // indexFlag
        }

        private static byte[] EncodeField(FieldSpec field, object? value)
        {
            switch (field.Type)
            {
                case 'N':
                case 'F':
                    return PadLeftAscii(FormatNumeric(field, value), field.Len);

                case 'C':
                    if (value is byte[] rawBytes)
                    {
                        return PadRightBytes(rawBytes, field.Len);
                    }
                    return PadRightAscii(value as string ?? string.Empty, field.Len);

                case 'D':
                    {
                        DateTime date = RequireDateTime(field, value);
                        return Encoding.ASCII.GetBytes(date.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
                    }

                case 'L':
                    {
                        bool flag = value is bool boolValue && boolValue;
                        return new[] { flag ? (byte)'Y' : (byte)'N' };
                    }

                case 'T':
                    {
                        DateTime timestamp = RequireDateTime(field, value);
                        int julianDay = ToJulianDayNumber(timestamp.Year, timestamp.Month, timestamp.Day);
                        int millisecondsSinceMidnight = (int)timestamp.TimeOfDay.TotalMilliseconds;
                        var buffer = new byte[8];
                        BitConverter.GetBytes(julianDay).CopyTo(buffer, 0);
                        BitConverter.GetBytes(millisecondsSinceMidnight).CopyTo(buffer, 4);
                        return buffer;
                    }

                default:
                    throw new NotSupportedException($"Field type '{field.Type}' is not supported by DbfFileBuilder.");
            }
        }

        private static DateTime RequireDateTime(FieldSpec field, object? value)
        {
            if (value is DateTime dt)
            {
                return dt;
            }

            throw new ArgumentException($"Field '{field.Name}' (type '{field.Type}') requires a DateTime value.", nameof(value));
        }

        private static string FormatNumeric(FieldSpec field, object? value)
        {
            string format = field.DecimalCount > 0 ? "F" + field.DecimalCount : "F0";

            return value switch
            {
                null => "0",
                string s => s,
                decimal dec => dec.ToString(format, CultureInfo.InvariantCulture),
                double dbl => dbl.ToString(format, CultureInfo.InvariantCulture),
                float flt => flt.ToString(format, CultureInfo.InvariantCulture),
                int or long or short or byte => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0",
                _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0"
            };
        }

        private static byte[] PadLeftAscii(string value, int width)
        {
            string padded = value.Length >= width ? value.Substring(value.Length - width) : value.PadLeft(width);
            return Encoding.ASCII.GetBytes(padded);
        }

        private static byte[] PadRightAscii(string value, int width)
        {
            string padded = value.Length >= width ? value.Substring(0, width) : value.PadRight(width);
            return Encoding.ASCII.GetBytes(padded);
        }

        /// <summary>
        /// Raw-byte counterpart to <see cref="PadRightAscii"/> (D-14-07): pads with 0x20 (the same
        /// pad character PadRightAscii produces via String.PadRight) to exactly <paramref name="width"/>
        /// bytes, truncating a longer input and padding a shorter one. Copies the caller's bytes
        /// directly -- never encodes them -- so a fixture can state a raw non-ASCII byte on disk
        /// without the builder deriving it from any codepage table (D-03 circularity rule).
        /// </summary>
        private static byte[] PadRightBytes(byte[] value, int width)
        {
            var result = new byte[width];
            for (int i = 0; i < width; i++)
            {
                result[i] = 0x20;
            }
            Array.Copy(value, result, Math.Min(value.Length, width));
            return result;
        }

        private static void WriteInt16LE(Stream stream, short value)
        {
            stream.WriteByte((byte)(value & 0xFF));
            stream.WriteByte((byte)((value >> 8) & 0xFF));
        }

        private static void WriteInt32LE(Stream stream, int value)
        {
            stream.WriteByte((byte)(value & 0xFF));
            stream.WriteByte((byte)((value >> 8) & 0xFF));
            stream.WriteByte((byte)((value >> 16) & 0xFF));
            stream.WriteByte((byte)((value >> 24) & 0xFF));
        }

        private static void WriteZeros(Stream stream, int count)
        {
            for (int i = 0; i < count; i++)
            {
                stream.WriteByte(0);
            }
        }
    }
}
