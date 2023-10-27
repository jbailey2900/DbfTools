using CommandLine;

namespace Dbf2ClassGenerator.Options
{
    [Verb("single", HelpText = "Process a single DBF to cs file.")]
    internal class SingleOption
    {
        [Option('i', "input", Required = true, HelpText = @"DBF file to read for processing, ie '-i c:\temp\emp.dbf'")]
        public string InputFile { get; set; }

        [Option('o', "output", Required = true, HelpText = @"Output file to write, ie '-o c:\temp\emp.cs'")]
        public string OutputFile { get; set; }

        [Option('c', "classname", Required = false, HelpText = "Set the class name, ie 'Employees'")]
        public string ClassName { get; set; }

        [Option('f', "force", Required = false, HelpText = "Force overwrite of output file if it exists", Default = false)]
        public bool Force { get; set; }

        [Option('d', "display", Required = false, HelpText = "Print generated class to screen")]
        public bool Display { get; set; }

        [Option('v', "verbose", Required = false, Hidden = true)]
        public bool Verbose { get; set; }
    }
}