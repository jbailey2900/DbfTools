using System;
using System.Data;
using System.IO;
using DbfTools;

namespace DbfToolsTests
{
    // Real-Aloha integration tests (TEST-10, TEST-11, D-08, D-09).
    //
    // These tests exercise a REAL Aloha POS DBF table supplied by the developer via the
    // DBFTOOLS_ALOHA_PATH environment variable. They are excluded from CI at DISCOVERY time by the
    // [TestCategory("Integration")] filter (`dotnet test --filter "TestCategory!=Integration"`), not
    // by Assert.Inconclusive - TEST-10 rejects Assert.Inconclusive as the CI EXCLUSION MECHANISM
    // because an Inconclusive result currently fails builds rather than skipping. CI never even
    // DISCOVERS these tests, so the Inconclusive path below only ever runs on a developer machine
    // that has not set the env var. The exclusion mechanism is the filter; Inconclusive is just a
    // helpful local message.
    //
    // NO PII IN ASSERTIONS (TEST-11): these tests run against real customer data. Every assertion
    // here checks STRUCTURE (row counts, column counts, descriptor counts) - never a customer VALUE.
    // Do not hardcode a real name, address, phone number, or account number as an expected constant,
    // print parsed record values to the console, or write parsed output to any file in the repo. Git
    // history is permanent - a single accidental commit of real data or its values is not undoable.
    [TestClass]
    public class IntegrationTests
    {
        private static string? GetAlohaPath()
        {
            return Environment.GetEnvironmentVariable("DBFTOOLS_ALOHA_PATH");
        }

        [TestCategory("Integration")]
        [TestMethod]
        public void RealAlohaTable_ReadDbf_ProducesStructurallyValidDataTable()
        {
            string? path = GetAlohaPath();
            if (string.IsNullOrEmpty(path))
            {
                Assert.Inconclusive("Set DBFTOOLS_ALOHA_PATH to run this test");
                return;
            }

            // A stale env var on a developer machine is not a code defect - report Inconclusive,
            // not a failure.
            if (!File.Exists(path))
            {
                Assert.Inconclusive($"DBFTOOLS_ALOHA_PATH is set but does not point to an existing file: {path}");
                return;
            }

            int descriptorCount = new DbfFieldReader().ReadDbf(path).Count;

            DataTable table = DbfReader.ReadDataTable(path);

            Assert.IsNotNull(table);
            Assert.IsTrue(table.Rows.Count > 0, "Expected at least one non-deleted record.");
            Assert.AreEqual(descriptorCount, table.Columns.Count,
                "DataTable column count should match the table's field descriptor count.");
        }

        [TestCategory("Integration")]
        [TestMethod]
        public void RealAlohaTable_DbfFieldReader_ReadsFieldDescriptors()
        {
            string? path = GetAlohaPath();
            if (string.IsNullOrEmpty(path))
            {
                Assert.Inconclusive("Set DBFTOOLS_ALOHA_PATH to run this test");
                return;
            }

            if (!File.Exists(path))
            {
                Assert.Inconclusive($"DBFTOOLS_ALOHA_PATH is set but does not point to an existing file: {path}");
                return;
            }

            var fieldReader = new DbfFieldReader();
            var fields = fieldReader.ReadDbf(path);

            Assert.IsNotNull(fields);
            Assert.IsTrue(fields.Count > 0, "Expected at least one field descriptor.");
        }
    }
}
