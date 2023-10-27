using Dbf2ClassGenerator.Options;
using DbfTools;

namespace Dbf2ClassGenerator.Tasks
{
    internal class BatchRun
    {
        public static void Process(BatchOption option)
        {
            option.InputDirectory = Environment.ExpandEnvironmentVariables(option.InputDirectory);
            option.OutputDirectory = string.IsNullOrEmpty(option.OutputDirectory) ? option.InputDirectory : Environment.ExpandEnvironmentVariables(option.OutputDirectory);

            if (option.Verbose)
            {
                Logger.Log("info", "Dbf2Class configured options (batch mode):");
                Logger.Log("info", $"InputDirectory: {option.InputDirectory}");
                Logger.Log("info", $"OutputDirectory: {option.OutputDirectory}");
            }

            if (!Directory.Exists(option.InputDirectory))
            {
                Logger.Log("error", $"Input directory {option.InputDirectory} does not exist.");
                Environment.Exit(1);
            }

            if (!Directory.Exists(option.OutputDirectory))
            {
                Logger.Log("error", $"Output directory {option.OutputDirectory} does not exist.");
                Environment.Exit(1);
            }

            var files = Directory.GetFiles(option.InputDirectory, "*.dbf");
            foreach (var file in files)
            {
                Logger.Log("info", $"Reading field descriptors: {file}");
                var dbfReader = new DbfFieldReader();
                var fieldDescriptors = dbfReader.ReadDbf(file);
                var className = Path.GetFileNameWithoutExtension(file);
                var classText = Common.GenerateCSharpClass(dbfReader, fieldDescriptors, className);
                var outputFile = Path.Combine(option.OutputDirectory, $"{className}.cs");
                Logger.Log("info", $"Writing to {outputFile}");
                File.WriteAllText(outputFile, classText);
            }
        }
    }
}