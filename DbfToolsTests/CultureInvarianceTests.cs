using System.Data;
using System.Globalization;
using DbfTools;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// CR-03 regression guard. Every numeric parse in the library used to run under the CURRENT
    /// CULTURE. A DBF numeric field is ASCII with a '.' decimal separator -- that is fixed by the FILE
    /// FORMAT, not by the culture of the machine doing the reading.
    ///
    /// On a machine whose culture uses ',' as the decimal separator (de-DE, fr-FR, and most of the EU),
    /// NumberStyles.Number treats '.' as a GROUP separator:
    ///
    ///     decimal.TryParse("1234.56")  -> true     (the IsNumber gate passes)
    ///     decimal.Parse("1234.56")     -> 123456   (the value is silently multiplied by 100)
    ///
    /// No exception, no warning, wrong answer -- and the gate did not catch it because the gate had the
    /// same bug. This matters concretely: the library is about to ship as a NuGet package restored on
    /// machines and CI runners the author does not control.
    ///
    /// The rest of the suite cannot catch this, because it is already invariant-pinned: FieldTypeTests
    /// passes CultureInfo.InvariantCulture to its own EXPECTED-value parse, so it would keep passing on
    /// a de-DE machine while the parser returned garbage. These tests deliberately run the PARSER under
    /// a comma-decimal culture, which is the only construction that can detect the defect.
    /// </summary>
    [TestClass]
    public class CultureInvarianceTests
    {
        /// <summary>File-local fixture POCO.</summary>
        internal class MoneyRecord
        {
            public decimal Amount { get; set; }
            public long Qty { get; set; }
            public double Rate { get; set; }
        }

        private const decimal ExpectedAmount = 1234.56m;
        private const long ExpectedQty = 4321L;
        private const double ExpectedRate = 78.9d;

        private static string? _path;

        [ClassInitialize]
        public static void ClassInitialize(TestContext _)
        {
            _path = new DbfFileBuilder()
                .WithField("AMOUNT", 'N', 10, 2)
                .WithField("QTY", 'N', 6, 0)
                .WithField("RATE", 'F', 8, 1)
                .WithRecord(false, ExpectedAmount, ExpectedQty, ExpectedRate)
                .BuildToTempFile();
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            if (_path != null && File.Exists(_path))
            {
                File.Delete(_path);
            }
        }

        /// <summary>
        /// Runs <paramref name="action"/> with the thread's current culture forced to a comma-decimal
        /// locale, restoring the original culture afterwards even if the action throws.
        /// </summary>
        private static void UnderCommaDecimalCulture(Action action)
        {
            CultureInfo original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");

                // Guard the guard: if this ever stops being a comma-decimal culture, these tests would
                // silently stop testing anything.
                Assert.AreEqual(",", CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator,
                    "Fixture assumption broken: de-DE must use ',' as its decimal separator for this test to mean anything.");

                action();
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        }

        [TestMethod]
        public void ReadDbfGeneric_UnderCommaDecimalCulture_ParsesDecimalPointCorrectly()
        {
            UnderCommaDecimalCulture(() =>
            {
                List<MoneyRecord> records = DbfReader.ReadDbf<MoneyRecord>(_path!);

                Assert.AreEqual(1, records.Count);

                // Before the fix this was 123456m -- the currency value multiplied by 100.
                Assert.AreEqual(ExpectedAmount, records[0].Amount);
                Assert.AreEqual(ExpectedQty, records[0].Qty);
                Assert.AreEqual(ExpectedRate, records[0].Rate, 0.001d);
            });
        }

        [TestMethod]
        public void ReadDataTable_UnderCommaDecimalCulture_ParsesDecimalPointCorrectly()
        {
            UnderCommaDecimalCulture(() =>
            {
                DataTable table = DbfReader.ReadDataTable(_path!);

                Assert.AreEqual(1, table.Rows.Count);
                Assert.AreEqual(ExpectedAmount, table.Rows[0]["AMOUNT"]);
                Assert.AreEqual(ExpectedQty, table.Rows[0]["QTY"]);
                Assert.AreEqual(ExpectedRate, (double)table.Rows[0]["RATE"], 0.001d);
            });
        }

        [TestMethod]
        public void DbfFieldReader_UnderCommaDecimalCulture_ComputesCorrectMinMax()
        {
            UnderCommaDecimalCulture(() =>
            {
                var reader = new DbfFieldReader();
                reader.ReadDbf(_path!);

                // QTY is the only zero-scale 'N' column, so it is the only one DbfFieldReader tracks.
                Assert.AreEqual(ExpectedQty, reader.MaxValues["QTY"]);
                Assert.AreEqual(ExpectedQty, reader.MinValues["QTY"]);
            });
        }

        [TestMethod]
        public void ReadDbfGeneric_ProducesIdenticalValuesUnderInvariantAndCommaDecimalCultures()
        {
            // The load-bearing property stated directly: the file format is invariant, so the parsed
            // result must not depend on the reading machine's locale at all.
            List<MoneyRecord> invariantRecords = DbfReader.ReadDbf<MoneyRecord>(_path!);

            UnderCommaDecimalCulture(() =>
            {
                List<MoneyRecord> commaRecords = DbfReader.ReadDbf<MoneyRecord>(_path!);

                Assert.AreEqual(invariantRecords[0].Amount, commaRecords[0].Amount);
                Assert.AreEqual(invariantRecords[0].Qty, commaRecords[0].Qty);
                Assert.AreEqual(invariantRecords[0].Rate, commaRecords[0].Rate, 0.001d);
            });
        }
    }
}
