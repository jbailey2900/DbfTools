using DbfTools;
using DbfTools.Structs;
using DbfToolsTests.Fixtures;

namespace DbfToolsTests
{
    /// <summary>
    /// Pins DbfFieldReader.ReadDbf()'s return value AND its Min/MaxValues statistics by exact,
    /// hand-computed value (TEST-06). Phase 2's API-01 swap has landed: DbfFieldReader.ReadDbf() now
    /// returns List&lt;FieldDescriptor&gt; instead of the prior untyped legacy collection type -- NOT
    /// records -- and this file is the by-value proof that the swap did not change any descriptor's
    /// parsed value.
    ///
    /// The fixture below is heterogeneous and non-sentinel (D-04): two 'N' fields with count == 0
    /// (QTY1, QTY2 -- tracked in Min/MaxValues, with a wide spread of distinct values including one
    /// NEGATIVE value on QTY1 for a stronger min assertion), one 'N' field with count > 0 (AMOUNT -- a
    /// decimal field, deliberately SKIPPED by the stats loop at DbfFieldReader.cs:69 and pinned absent
    /// from both dictionaries), one 'C' field, and one 'D' field (both flow through the `default` arm
    /// and are read-and-discarded without affecting the stats).
    ///
    /// Expected min/max values below are HAND-COMPUTED from the fixture's literal values, not
    /// re-derived via LINQ over the same data -- re-deriving them the same way would prove nothing.
    ///
    /// `DbfFieldReader` is an INSTANCE class (unlike the static `DbfReader`). Its MinValues/MaxValues
    /// USED TO accumulate across calls on the same instance -- a hazard this file merely DOCUMENTED
    /// rather than fixed. WR-07 has now removed it: ReadDbf() clears both dictionaries on entry, so a
    /// second call describes only the second file. StatisticsDoNotAccumulateAcrossCalls (below) is the
    /// executable guard. A fresh instance is still created per test method.
    /// </summary>
    [TestClass]
    public class DbfFieldReaderTests
    {
        private static string? _dbfPath;

        [ClassInitialize]
        public static void ClassInitialize(TestContext _)
        {
            // QTY1 ('N', count == 0): 500, -120, 300 -> hand-computed min = -120, max = 500.
            // QTY2 ('N', count == 0): 45, 999, 7 -> hand-computed min = 7, max = 999.
            // AMOUNT ('N', count == 2): a decimal field, skipped entirely by the stats loop.
            _dbfPath = new DbfFileBuilder()
                .WithField("QTY1", 'N', 6, 0)
                .WithField("QTY2", 'N', 5, 0)
                .WithField("AMOUNT", 'N', 9, 2)
                .WithField("CODE", 'C', 5)
                .WithField("ADATE", 'D', 8)
                .WithRecord(false, 500, 45, 123.45m, "AB1", new DateTime(2020, 1, 15))
                .WithRecord(false, -120, 999, 678.90m, "CD22", new DateTime(2021, 6, 22))
                .WithRecord(false, 300, 7, 111.11m, "EF3", new DateTime(2022, 11, 30))
                .BuildToTempFile();
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            if (_dbfPath != null && File.Exists(_dbfPath))
            {
                File.Delete(_dbfPath);
            }
        }

        [TestMethod]
        public void ReadDbf_ReturnsFieldDescriptorsByValue()
        {
            var reader = new DbfFieldReader();

            List<FieldDescriptor> fields = reader.ReadDbf(_dbfPath!);

            Assert.AreEqual(5, fields.Count);

            AssertFieldDescriptor(fields[0], "QTY1", 'N', 6, 0);
            AssertFieldDescriptor(fields[1], "QTY2", 'N', 5, 0);
            AssertFieldDescriptor(fields[2], "AMOUNT", 'N', 9, 2);
            AssertFieldDescriptor(fields[3], "CODE", 'C', 5, 0);
            AssertFieldDescriptor(fields[4], "ADATE", 'D', 8, 0);
        }

        [TestMethod]
        public void StatisticsDoNotAccumulateAcrossCalls_SecondFileDescribesOnlyItself()
        {
            // WR-07: neither dictionary was cleared on entry, so calling ReadDbf() twice on the same
            // instance -- for two DIFFERENT files -- silently MERGED their statistics under whatever
            // field names collided. The caller then got a min/max describing NEITHER file.
            //
            // The second fixture reuses the column name QTY1 (the collision that makes the merge
            // visible) with a value range strictly INSIDE the first file's: if the old accumulating
            // behavior returns, min stays -120 and max stays 500 instead of tracking file 2's 10..20.
            string secondPath = new DbfFileBuilder()
                .WithField("QTY1", 'N', 6, 0)
                .WithRecord(false, 10)
                .WithRecord(false, 20)
                .BuildToTempFile();

            try
            {
                var reader = new DbfFieldReader();

                reader.ReadDbf(_dbfPath!);
                Assert.AreEqual(500L, reader.MaxValues["QTY1"], "Sanity check: file 1's statistics.");
                Assert.AreEqual(-120L, reader.MinValues["QTY1"]);

                reader.ReadDbf(secondPath);

                Assert.AreEqual(20L, reader.MaxValues["QTY1"],
                    "MaxValues still carries file 1's 500 -- the statistics accumulated across calls.");
                Assert.AreEqual(10L, reader.MinValues["QTY1"],
                    "MinValues still carries file 1's -120 -- the statistics accumulated across calls.");

                // File 1's other tracked column must be GONE entirely: it is not in file 2.
                Assert.IsFalse(reader.MaxValues.ContainsKey("QTY2"),
                    "QTY2 belongs to file 1 only; it must not survive into file 2's statistics.");
                Assert.IsFalse(reader.MinValues.ContainsKey("QTY2"));
            }
            finally
            {
                File.Delete(secondPath);
            }
        }

        private static void AssertFieldDescriptor(FieldDescriptor descriptor, string expectedName, char expectedType, byte expectedLen, byte expectedCount)
        {
            Assert.AreEqual(expectedName, descriptor.fieldName);
            Assert.AreEqual(expectedType, descriptor.fieldType);
            Assert.AreEqual(expectedLen, descriptor.fieldLen);
            Assert.AreEqual(expectedCount, descriptor.count);
        }

        [TestMethod]
        public void ReadDbf_ComputesHandComputedMinMaxForIntegerNFields()
        {
            var reader = new DbfFieldReader();

            reader.ReadDbf(_dbfPath!);

            // QTY1 values across the 3 records: 500, -120, 300 -> hand-computed min = -120, max = 500.
            Assert.AreEqual(-120L, reader.MinValues["QTY1"]);
            Assert.AreEqual(500L, reader.MaxValues["QTY1"]);

            // QTY2 values across the 3 records: 45, 999, 7 -> hand-computed min = 7, max = 999.
            Assert.AreEqual(7L, reader.MinValues["QTY2"]);
            Assert.AreEqual(999L, reader.MaxValues["QTY2"]);
        }

        [TestMethod]
        public void ReadDbf_ExcludesDecimalNFieldFromMinMaxStatistics()
        {
            var reader = new DbfFieldReader();

            reader.ReadDbf(_dbfPath!);

            // AMOUNT has count == 2 (a decimal field) -- DbfFieldReader.cs:69 skips it entirely from
            // the stats loop, so it must never appear in either dictionary.
            Assert.IsFalse(reader.MinValues.ContainsKey("AMOUNT"));
            Assert.IsFalse(reader.MaxValues.ContainsKey("AMOUNT"));
        }
    }
}
