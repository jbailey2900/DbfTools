using CommandLine;
using CommandLine.Text;
using Dbf2ClassGenerator.Options;
using Dbf2ClassGenerator.Tasks;

var parser = new Parser(config => config.HelpWriter = null);
var parserResult = parser.ParseArguments<SingleOption, BatchOption>(args);
parserResult
    .WithParsed<SingleOption>(SingleRun.Process)
    .WithParsed<BatchOption>(BatchRun.Process)
    .WithNotParsed(errs =>
    {
        var helpText = HelpText.AutoBuild(parserResult, h =>
        {
            h.AdditionalNewLineAfterOption = false;
            h.Heading = "DbfToClass - A simple DBF to c# class generator";
            return HelpText.DefaultParsingErrorsHandler(parserResult, h);
        }, e => e);
        Console.WriteLine(helpText);
    });

