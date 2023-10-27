using Dbf2ClassGenerator.Options;
using DbfTools;

namespace Dbf2ClassGenerator.Tasks
{
    internal class SingleRun
    {
        public static void Process(SingleOption option)
        {
            if (option.Verbose)
            {
                Logger.Log("info", "Dbf2Class configured options (single mode):");
                Logger.Log("info", $"Input file: {option.InputFile}");
                Logger.Log("info", $"Output file: {option.OutputFile}");
                Logger.Log("info", $"Force: {option.Force}");
                Logger.Log("info", $"Class name: {option.ClassName}");
                Logger.Log("info", $"Display: {option.Display}");
                Logger.Log("", "");
            }

            option.InputFile = Environment.ExpandEnvironmentVariables(option.InputFile);
            if (!File.Exists(option.InputFile))
            {
                Console.WriteLine($"{option.InputFile} does not exist.");
                Environment.Exit(1);
            }

            Logger.Log("info", "Reading dbf file field descriptors");
            var dbfFieldReader = new DbfFieldReader();
            var fieldDescriptors = dbfFieldReader.ReadDbf(option.InputFile);
            if (fieldDescriptors.Count == 0)
            {
                Console.WriteLine($"No fields found in {option.InputFile}.");
                Environment.Exit(2);
            }

            if (string.IsNullOrEmpty(option.ClassName))
            {
                Logger.Log("info", "Using output file name as class name");
                option.ClassName = Path.GetFileNameWithoutExtension(option.OutputFile);
            }

            Logger.Log("info", "Generating class string");
            var classText = Common.GenerateCSharpClass(dbfFieldReader, fieldDescriptors, option.ClassName);
            if (option.Display)
            {
                Console.WriteLine(classText);
            }

            option.OutputFile = Environment.ExpandEnvironmentVariables(option.OutputFile);
            if (File.Exists(option.OutputFile) && !option.Force)
            {
                Console.WriteLine($"Output file {option.OutputFile} already exists. Overwrite? (y/N)");
                var response = Console.ReadLine();
                if (response?.ToLower() == "y")
                {
                    File.WriteAllText(option.OutputFile, classText);
                }
            }
            else
            {
                Logger.Log("info", $"Writing to {option.OutputFile}");
                File.WriteAllText(option.OutputFile, classText);
            }

            Logger.Log("info", "Finished");
        }
    }
}