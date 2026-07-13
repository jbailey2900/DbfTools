using Dbf2ClassGenerator;
using DbfTools;
using DbfTools.Structs;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// CR-04 regression guard: Dbf2ClassGenerator's OUTPUT must remain readable by
    /// DbfReader.ReadDbf&lt;T&gt;(). Nothing enforced that before -- the two sides of the
    /// generate-then-read round trip drifted out of contract with each other:
    ///
    /// 1. MapDbTypeToCSharpType's `default:` arm returned "object", so for ANY column type the
    ///    generator did not recognize (a Memo 'M' column, say) it emitted a DECLARED property. Plan
    ///    02-04 then added a throwing `default:` arm to DbfReader that fires precisely when a column
    ///    has an undecodable type byte AND a property is declared for it. So a generated class for a
    ///    real Aloha table containing a Memo column made the reader throw
    ///    DbfFormatException(UnsupportedFieldType). Before that plan it silently misaligned; after it,
    ///    it hard-failed -- a NEW break of the round trip.
    ///
    /// 2. 'T' had no case at all, so it fell into that same `default:` -> "object". But the reader
    ///    FULLY SUPPORTS 'T'; it just only assigns when the property type is DateTime. So the
    ///    generated `object Tstamp` property silently never received a value: quiet data loss on a
    ///    supported type.
    ///
    /// These tests assert against the generator's emitted SOURCE TEXT rather than compiling it, which
    /// is sufficient to pin both contract violations.
    /// </summary>
    [TestClass]
    public class GeneratorRoundTripTests
    {
        private static string GenerateFor(string dbfPath, string className)
        {
            var fieldReader = new DbfFieldReader();
            List<FieldDescriptor> descriptors = fieldReader.ReadDbf(dbfPath);
            return Common.GenerateCSharpClass(fieldReader, descriptors, className);
        }

        [TestMethod]
        public void UnsupportedColumnType_IsNotDeclaredAsAProperty_SoTheReaderCanStillReadTheClass()
        {
            // Build MEMOFIELD as a normal 'C' column (so its bytes are deterministic), then patch its
            // field descriptor's type byte to 'M' -- the same construction KnownDefectsTests uses.
            // Offset: header (32) + BEFORE's descriptor (32) + 11 (type byte offset within a 32-byte
            // FieldDescriptor) = 75.
            byte[] bytes = new DbfFileBuilder()
                .WithField("BEFORE", 'C', 4)
                .WithField("MEMOFIELD", 'C', 10)
                .WithField("AFTER", 'C', 4)
                .WithRecord(false, "PRE1", "1234567890", "POST")
                .Build();

            bytes = DbfFileBuilder.FlipByte(bytes, 75, (byte)'M');
            string path = DbfFileBuilder.WriteToTempFile(bytes);

            try
            {
                string generated = GenerateFor(path, "MemoTable");

                // The supported columns are still declared...
                StringAssert.Contains(generated, "public string BEFORE { get; set; }");
                StringAssert.Contains(generated, "public string AFTER { get; set; }");

                // ...but the undecodable one must NOT be. Emitting `public object MEMOFIELD` here is
                // exactly what made ReadDbf<T>() throw on the generated class.
                Assert.IsFalse(
                    generated.Contains("public object MEMOFIELD"),
                    "The generator emitted a property for a column DbfTools cannot decode. " +
                    "ReadDbf<T>() throws DbfFormatException(UnsupportedFieldType) for exactly that shape.");

                Assert.IsFalse(
                    generated.Contains("object"),
                    "The generator must never emit an `object` property: every `object` property is either " +
                    "an undecodable column (which makes the reader throw) or a supported column the " +
                    "generator failed to map (which silently loses the value).");

                // The column is documented as intentionally unmapped rather than silently vanishing.
                StringAssert.Contains(generated, "MEMOFIELD");
                StringAssert.Contains(generated, "not supported by DbfTools");
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void TimestampColumn_IsMappedToDateTime_NotObject()
        {
            // 'T' is FULLY SUPPORTED by the reader -- but the generator had no case for it, so it fell
            // into default: -> "object", and DbfReader only assigns a 'T' value when the property type
            // is DateTime. The generated property therefore never received a value.
            string path = new DbfFileBuilder()
                .WithField("TSTAMP", 'T', 8)
                .WithField("CODE", 'C', 4)
                .WithRecord(false, new DateTime(2023, 5, 10, 14, 30, 0), "WXYZ")
                .BuildToTempFile();

            try
            {
                string generated = GenerateFor(path, "StampTable");

                StringAssert.Contains(generated, "public DateTime TSTAMP { get; set; }");
                Assert.IsFalse(
                    generated.Contains("public object TSTAMP"),
                    "'T' is a type the reader fully supports; mapping it to `object` loses the value silently.");
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void EverySupportedColumnType_RoundTripsToItsExpectedCSharpType()
        {
            string path = new DbfFileBuilder()
                .WithField("QTY", 'N', 6, 0)
                .WithField("AMOUNT", 'N', 10, 2)
                .WithField("CODE", 'C', 4)
                .WithField("ADATE", 'D', 8)
                .WithField("TSTAMP", 'T', 8)
                .WithField("ACTIVE", 'L', 1)
                .WithField("RATE", 'F', 8, 1)
                .WithRecord(false, 42, 12.34m, "WXYZ", new DateTime(2023, 5, 10),
                    new DateTime(2023, 5, 10, 14, 30, 0), true, 7.5d)
                .BuildToTempFile();

            try
            {
                string generated = GenerateFor(path, "AllTypes");

                StringAssert.Contains(generated, "public int QTY { get; set; }");
                StringAssert.Contains(generated, "public decimal AMOUNT { get; set; }");
                StringAssert.Contains(generated, "public string CODE { get; set; }");
                StringAssert.Contains(generated, "public DateTime ADATE { get; set; }");
                StringAssert.Contains(generated, "public DateTime TSTAMP { get; set; }");
                StringAssert.Contains(generated, "public bool ACTIVE { get; set; }");
                StringAssert.Contains(generated, "public double RATE { get; set; }");
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
