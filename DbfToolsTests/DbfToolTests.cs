using System;
using System.IO;
using DbfTools;

namespace DbfToolsTests
{
    [TestClass]
    public class DbfToolTests
    {
        [TestMethod]
        public void TestReadDbf()
        {
            // Resolve next to the test DLL (plan 01 added CopyToOutputDirectory for sample.dbf)
            // instead of a machine-specific absolute path (TEST-08, D-11).
            string dbfFile = Path.Combine(AppContext.BaseDirectory, "sample.dbf");

            // ReadDbf<T>() returns an empty list for a missing file rather than throwing, so a
            // broken copy-to-output would otherwise surface as a confusing zero-record assertion
            // failure below. Fail loudly with the expected path instead.
            Assert.IsTrue(File.Exists(dbfFile), $"Expected fixture at {dbfFile} - check DbfToolsTests.csproj CopyToOutputDirectory for sample.dbf.");

            List<Sample> result = DbfReader.ReadDbf<Sample>(dbfFile);

            Assert.IsNotNull(result);

            // sample.dbf's header reports numRecords = 50, but the parser skips delete-flagged
            // (0x2A) records, and 2 of the 50 are flagged deleted - verified empirically by
            // running this test, not assumed from the header count.
            Assert.AreEqual(48, result.Count);

            Sample first = result[0];
            // Non-PII fields (CUST_NO, FRST_CNTCT) plus NAME/CITY, which are from the well-known
            // "Kauai Dive Shoppe" sample dataset used in dBASE/FoxPro tutorials since the 1990s -
            // obviously synthetic demo data, not real Aloha POS customer data (TEST-11).
            Assert.AreEqual(1221, first.CUST_NO);
            Assert.AreEqual("Kauai Dive Shoppe", first.NAME);
            Assert.AreEqual("Kapaa Kauai", first.CITY);
            Assert.AreEqual(new DateTime(1990, 4, 3), first.FRST_CNTCT);
        }
    }
}