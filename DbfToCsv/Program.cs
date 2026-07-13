using System.Data;
using System.Globalization;
using CommandLine;
using CsvHelper;
using DbfToCsv;

return Parser.Default.ParseArguments<Options>(args)
    .MapResult(Run, _ => 1);

static int Run(Options opts)
{
    if (!File.Exists(opts.Input))
    {
        Console.Error.WriteLine($"Input file not found: {opts.Input}");
        return 1;
    }

    try
    {
        DataTable table = DbfTools.DbfReader.ReadDataTable(opts.Input);
        WriteCsv(table, opts.Output);
        Console.WriteLine($"Wrote {table.Rows.Count} rows to {opts.Output}");
        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Failed: {ex.Message}");
        return 1;
    }
}

static void WriteCsv(DataTable table, string path)
{
    using var writer = new StreamWriter(path);          // overwrites if exists
    using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);

    foreach (DataColumn column in table.Columns)
        csv.WriteField(column.ColumnName);
    csv.NextRecord();

    foreach (DataRow row in table.Rows)
    {
        foreach (DataColumn column in table.Columns)
        {
            object value = row[column];
            csv.WriteField(value is DBNull ? string.Empty : value);
        }
        csv.NextRecord();
    }
}