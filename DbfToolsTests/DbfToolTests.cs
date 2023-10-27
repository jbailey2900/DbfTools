using DbfTools;

namespace DbfToolsTests
{
    [TestClass]
    public class DbfToolTests
    {
        [TestMethod]
        public void TestReadDbf()
        {
            string dbfFile = @"d:\sample.dbf";
            List<Sample> result = DbfReader.ReadDbf<Sample>(dbfFile);

            Assert.IsNotNull(result);
            Assert.IsTrue(result.Count > 0);
        }
    }
}