using CommandLine;

namespace Dbf2ClassGenerator.Options
{
    [Verb("batch", HelpText = "Processes directory of DBF files to cs.")]
    internal class BatchOption
    {
        [Option('i', "input", Required = true, HelpText = "Directory containing DBF files", Default = false)]
        public string InputDirectory { get; set; }

        [Option('o', "output", Required = false, HelpText = "Output directory to write cs files")]
        public string OutputDirectory { get; set; }

        [Option('v', "verbose", Required = false, Hidden = true)]
        public bool Verbose { get; set; }
    }
}