using System;
using System.IO;
using System.Reflection;
using DbfTools;

namespace PackSmoke
{
    // Classic Main-method shape, not top-level statements: net48's SDK default LangVersion is 7.3,
    // and this project is materialized outside the repository tree at CI time, so Directory.Build.props
    // (LangVersion 12.0, ImplicitUsings, Nullable) never reaches it. Explicit usings, no
    // nullable-reference annotations, a plain static Main -- all deliberate.
    public class Program
    {
        public static int Main()
        {
            // Resolve smoke.dbf relative to the assembly location, never the process working
            // directory -- mirrors the assembly-relative fixture resolution this repo already
            // established in DbfToolsTests (TEST-08).
            string assemblyDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string dbfPath = Path.Combine(assemblyDir, "smoke.dbf");

            // The GENERIC/reflection path (the DataTable-returning overload is deliberately not
            // used here). Proving this path survives packaging is the entire point of PackSmoke:
            // DbfTools maps DBF columns to CLR properties BY NAME via reflection, and a packaging
            // defect (wrong assembly, wrong lib/ TFM folder, a stale cache hit) could leave the
            // assembly loadable while this mapping is silently broken.
            var records = DbfReader.ReadDbf<SmokeRecord>(dbfPath);

            if (records.Count != 2)
            {
                Console.Error.WriteLine("Expected 2 surviving records (the delete-flagged 'Deleted Ghost Corp' must be skipped), found " + records.Count + ".");
                return 1;
            }

            SmokeRecord first = records[0];
            if (first.CUST_NO != 100234)
            {
                Console.Error.WriteLine("Record 0 CUST_NO mismatch: expected 100234, got " + first.CUST_NO);
                return 1;
            }
            // NAME is compared UNPADDED: ReadDbf<T>() TRIMS 'C' values (unlike the DataTable-
            // returning overload, which is what SmokeFixtureTests.cs asserts against with a
            // fixed-width, space-padded comparison). Comparing against a padded string here would
            // fail for the wrong reason.
            if (first.NAME != "Anchor Bay Trading")
            {
                Console.Error.WriteLine("Record 0 NAME mismatch: expected 'Anchor Bay Trading', got '" + first.NAME + "'");
                return 1;
            }
            if (first.BALANCE != 1250.75m)
            {
                Console.Error.WriteLine("Record 0 BALANCE mismatch: expected 1250.75, got " + first.BALANCE);
                return 1;
            }
            if (first.OPENED != new DateTime(2019, 3, 14))
            {
                Console.Error.WriteLine("Record 0 OPENED mismatch: expected 2019-03-14, got " + first.OPENED.ToString("O"));
                return 1;
            }
            if (first.ACTIVE != true)
            {
                Console.Error.WriteLine("Record 0 ACTIVE mismatch: expected true, got " + first.ACTIVE);
                return 1;
            }

            SmokeRecord second = records[1];
            if (second.CUST_NO != 317890)
            {
                Console.Error.WriteLine("Record 1 CUST_NO mismatch: expected 317890, got " + second.CUST_NO);
                return 1;
            }
            if (second.NAME != "Blue Heron Supply")
            {
                Console.Error.WriteLine("Record 1 NAME mismatch: expected 'Blue Heron Supply', got '" + second.NAME + "'");
                return 1;
            }
            if (second.BALANCE != 42.10m)
            {
                Console.Error.WriteLine("Record 1 BALANCE mismatch: expected 42.10, got " + second.BALANCE);
                return 1;
            }
            if (second.OPENED != new DateTime(2022, 11, 30))
            {
                Console.Error.WriteLine("Record 1 OPENED mismatch: expected 2022-11-30, got " + second.OPENED.ToString("O"));
                return 1;
            }
            if (second.ACTIVE != false)
            {
                Console.Error.WriteLine("Record 1 ACTIVE mismatch: expected false, got " + second.ACTIVE);
                return 1;
            }

            // Positive control: 'Anchor Bay Trading' is a value that cannot be produced by a
            // defaulted/empty NAME property, so reaching this line proves ReadDbf<T>() actually
            // populated real field values, not just that the assembly loaded without throwing.
            Console.WriteLine("PackSmoke: ReadDbf<T>() reflection-by-name mapping survived packaging -- restored DbfTools as a real net48 PackageReference and read correct field values from smoke.dbf.");
            return 0;
        }
    }

    public class SmokeRecord
    {
        public int CUST_NO { get; set; }
        public string NAME { get; set; }
        public decimal BALANCE { get; set; }
        public DateTime OPENED { get; set; }
        public bool ACTIVE { get; set; }
    }
}
