using CommandLine;

namespace DbfToCsv
{
    internal class Options
    {
        [Option('i', "input", Required = true, HelpText = "Path to the source .dbf file.")]
        public string Input { get; set; } = string.Empty;

        [Option('o', "output", Required = true, HelpText = "Path to the destination .csv file.")]
        public string Output { get; set; } = string.Empty;
    }
}