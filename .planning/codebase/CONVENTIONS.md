# Coding Conventions

**Analysis Date:** 2026-07-13

## Naming Patterns

**Files:**
- PascalCase for all class files: `DbfReader.cs`, `DbfFieldReader.cs`, `Options.cs`
- Task/logic files: `SingleRun.cs`, `BatchRun.cs`
- Test files: `[ComponentName]Tests.cs` (e.g., `DbfToolTests.cs`)
- Test data fixtures: `sample.cs`

**Classes & Structs:**
- PascalCase: `DbfReader`, `DbfFieldReader`, `Logger`, `Options`
- Internal implementation classes: `internal class SingleOption`, `internal class BatchRun`
- Public API classes: `public class DbfReader`, `public class DbfFieldReader`
- Structs with InteropServices: `[StructLayout]` attributes (see `DbfTools/Structs/DbfHeader.cs`, `DbfTools/Structs/FieldDescriptor.cs`)

**Methods:**
- PascalCase for public and static methods: `ReadDbf`, `Process`, `Log`, `GenerateCSharpClass`
- Private helper methods: PascalCase (e.g., `private static bool IsNumber(string input)`)
- Local functions in Program.cs: camelCase (`Run`, `WriteCsv`) — see `DbfToCsv/Program.cs`

**Variables:**
- Local variables: camelCase (`dbfFile`, `buffer`, `record`, `handle`, `br`, `fieldDescriptors`)
- Properties: PascalCase (`Input`, `Output`, `InputFile`, `OutputFile`, `MaxValues`, `MinValues`)
- Struct fields: camelCase in struct definitions (e.g., `fieldName`, `fieldType`, `fieldLen`, `headerLen`, `numRecords`)
- Backing fields: auto-properties preferred (see `DbfTools/Options.cs`, `Dbf2ClassGenerator/Options/SingleOption.cs`)

**Types & Properties:**
- Auto-properties with initialization: `public string Input { get; set; } = string.Empty;` (see `DbfTools/Options.cs`)
- Some properties without initialization: `public string InputFile { get; set; }` (see `Dbf2ClassGenerator/Options/SingleOption.cs`)
- Private setters used: `public Dictionary<string, long> MaxValues { get; private set; }` (see `DbfTools/DbfFieldReader.cs`)

## Code Style

**Braces:**
- Allman style (opening brace on new line) throughout codebase
- Example from `DbfTools/DbfReader.cs`:
  ```csharp
  if (property == null)
  {
      continue;
  }
  ```
- Consistent 4-space indentation

**Nullable:**
- Enabled in all project files: `<Nullable>enable</Nullable>`
- String properties often initialized with `= string.Empty` to prevent nullability warnings
- Some properties left nullable intentionally (no initialization in option classes)

**var Usage:**
- Mixed approach: explicit types in older/lower-level code (`BinaryReader br`, `FileStream fs`)
- `var` used liberally in modern code: `var fields = new ArrayList()`, `var dbfReader = new DbfFieldReader()`
- Pattern varies by file age and context

**Implicit Usings:**
- Enabled in all projects: `<ImplicitUsings>enable</ImplicitUsings>`
- Global using for test projects: `global using Microsoft.VisualStudio.TestTools.UnitTesting;` (see `DbfToolsTests/GlobalUsings.cs`)

## Import Organization

**Pattern:**
1. System namespaces first
2. Third-party libraries next
3. Project namespaces last
4. Alphabetical within groups

**Example from `Dbf2ClassGenerator/Program.cs`:**
```csharp
using CommandLine;
using CommandLine.Text;
using Dbf2ClassGenerator.Options;
using Dbf2ClassGenerator.Tasks;
```

**Example from `DbfTools/DbfReader.cs`:**
```csharp
using System.Collections;
using System.Data;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using DbfTools.Structs;
```

## Option/Arguments Parsing

**Framework:** CommandLine.Parser (Version 2.9.1) — see all `.csproj` files

**Pattern - Single Verb:**
- Attribute-based configuration: `[Option('i', "input", Required = true, HelpText = "...")]`
- Properties use PascalCase naming: `public string Input { get; set; }`
- Example from `DbfTools/Options.cs`:
  ```csharp
  [Option('i', "input", Required = true, HelpText = "Path to the source .dbf file.")]
  public string Input { get; set; } = string.Empty;
  ```

**Pattern - Multiple Verbs (Subcommands):**
- Use `[Verb("name", HelpText = "...")]` attribute on option classes
- Parser configured with `ParseArguments<Option1, Option2>(args)` — see `Dbf2ClassGenerator/Program.cs`
- Handler methods registered with `.WithParsed<T>()` chaining
- Example from `Dbf2ClassGenerator/Program.cs`:
  ```csharp
  var parser = new Parser(config => config.HelpWriter = null);
  var parserResult = parser.ParseArguments<SingleOption, BatchOption>(args);
  parserResult
      .WithParsed<SingleOption>(SingleRun.Process)
      .WithParsed<BatchOption>(BatchRun.Process)
      .WithNotParsed(errs => { /* error handling */ });
  ```

**Option Class Pattern from `Dbf2ClassGenerator/Options/SingleOption.cs`:**
```csharp
[Verb("single", HelpText = "Process a single DBF to cs file.")]
internal class SingleOption
{
    [Option('i', "input", Required = true, HelpText = @"DBF file to read...")]
    public string InputFile { get; set; }
    
    [Option('f', "force", Required = false, HelpText = "...", Default = false)]
    public bool Force { get; set; }
}
```

## Logging

**Framework:** Custom internal logger class

**Location:** `Dbf2ClassGenerator/Logger.cs`

**Pattern:**
```csharp
internal class Logger
{
    public static void Log(string level, string message)
    {
        var dateTime = DateTime.Now.ToString("dd MMM yyyy HH:mm:ss");
        var logEntry = $"{dateTime} {level.ToUpper().PadRight(5)} - {message}";
        Console.WriteLine(logEntry);
    }
}
```

**Usage:**
- Called as `Logger.Log("info", "message")` or `Logger.Log("error", "message")`
- Pass empty string for blank lines: `Logger.Log("", "")`
- Timestamps automatically included in formatted output
- Levels: "info", "error" (converted to uppercase in output)

**Error Output:**
- Modern code uses `Console.Error.WriteLine()` for errors (see `DbfToCsv/Program.cs`)
- Legacy code uses `Console.WriteLine()` for all output (see `Dbf2ClassGenerator/Tasks/SingleRun.cs`)

## Error Handling

**Try-Catch Pattern:**
- Broad exception catching: `catch (Exception ex)`
- Try-catch-finally blocks used for resource cleanup
- Example from `DbfTools/DbfFieldReader.cs`:
  ```csharp
  BinaryReader br = null;
  try
  {
      br = new BinaryReader(File.OpenRead(dbfFile));
      // ... processing
  }
  finally
  {
      if (br != null)
          br.Close();
  }
  ```

**Validation Pattern:**
- Check before operations: `if (!File.Exists(file))` or `if (!Directory.Exists(path))`
- Return empty collections on validation failure: `return new ArrayList()` or `return new List<T>()`
- Example from `DbfTools/DbfFieldReader.cs`:
  ```csharp
  if (!File.Exists(dbfFile))
      return new ArrayList();
  ```

**Exit on Critical Error:**
- Use `Environment.Exit(exitCode)` for application-level errors — see `Dbf2ClassGenerator/Tasks/SingleRun.cs`
- Exit codes: 0 = success, 1 = critical error, 2 = data validation error
- Example:
  ```csharp
  if (!File.Exists(option.InputFile))
  {
      Console.WriteLine($"{option.InputFile} does not exist.");
      Environment.Exit(1);
  }
  ```

**Method-Level Return Pattern:**
- Use return values (int) for success/failure in static entry methods — see `DbfToCsv/Program.cs`
- Return 0 for success, non-zero for failure
- Example from `DbfToCsv/Program.cs`:
  ```csharp
  static int Run(Options opts)
  {
      try { /* ... */ return 0; }
      catch (Exception ex) { Console.Error.WriteLine(...); return 1; }
  }
  ```

**User Interaction on Error:**
- Prompt for confirmation: `Console.ReadLine()` — see `Dbf2ClassGenerator/Tasks/SingleRun.cs`
- Example:
  ```csharp
  Console.WriteLine($"Output file {option.OutputFile} already exists. Overwrite? (y/N)");
  var response = Console.ReadLine();
  if (response?.ToLower() == "y") { /* overwrite */ }
  ```

## Comments

**Inline Comments:**
- Used for field type mappings in switch statements
- Example from `Dbf2ClassGenerator/Common.cs`:
  ```csharp
  case 'N': // Number
      if (decimalCount > 0) return "decimal";
  case 'C': return "string";
  case 'D': return "DateTime";
  ```

**Block Comments:**
- Used for explaining binary format and DBF spec details
- Example from `DbfTools/DbfReader.cs`:
  ```csharp
  // All dbf field records begin with a deleted flag field. Deleted - 0x2A (asterisk) else 0x20 (space)
  if (recReader.ReadChar() == '*')
  {
      continue;
  }
  ```

**TODO/FIXME:**
- Commented-out code left in place (not ideal) — see `DbfTools/DbfReader.cs` lines 45-48

## Function Design

**Static Utility Methods:**
- Used for stateless operations: `Logger.Log()`, `Common.GenerateCSharpClass()`, `DbfReader.ReadDbf<T>()`
- Declared as `public static` for library code
- Declared as `private static` for internal helpers (e.g., `IsNumber()`)

**Method Size:**
- Methods range from 5 lines (simple parsers) to 150+ lines (complex data processing)
- Long methods in `DbfReader.cs` (~150 lines) handle complex binary parsing with multiple nested loops
- Shorter methods preferred for business logic (15-40 lines typical)

**Parameters:**
- Options objects passed as parameters: `Process(SingleOption option)`, `Process(BatchOption option)`
- Generic type parameters used: `ReadDbf<T>() where T : new()`
- Explicit types preferred over overloads

**Return Values:**
- Collections returned (List<T>, ArrayList, DataTable)
- Empty collections on error: `return new ArrayList()` instead of null
- Void for entry point methods (Task methods)
- Int for return codes in top-level methods

## Module Design

**Namespace Organization:**
- Root namespace for main APIs: `namespace DbfTools`
- Nested namespaces for features: `namespace Dbf2ClassGenerator.Options`, `namespace Dbf2ClassGenerator.Tasks`
- No namespace nesting in test projects (global using pattern)

**Exports:**
- Public classes export main APIs
- Internal classes hide implementation (option classes, task classes)
- Structs for data transfer (FieldDescriptor, DBFHeader)

**Barrel Files:**
- Not used (each class in separate file)

**Partial Classes:**
- Used for splitting functionality: `public partial class DbfReader` (see `DbfTools/DbfReader.cs` and `DbfTools/DtDbfReader.cs`)
- Allows separating generic and DataTable variants of same reader

---

*Convention analysis: 2026-07-13*
