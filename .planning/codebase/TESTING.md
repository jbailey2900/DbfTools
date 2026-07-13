# Testing Patterns

**Analysis Date:** 2026-07-13

## Test Framework

**Runner:**
- Microsoft.VisualStudio.TestTools.UnitTesting (MSTest)
- Test Adapter: MSTest.TestAdapter (Version 2.2.10)
- Test SDK: Microsoft.NET.Test.Sdk (Version 17.5.0)
- Config: Project configured as `<IsTestProject>true</IsTestProject>` in `DbfToolsTests/DbfToolsTests.csproj`

**Assertion Library:**
- Built-in MSTest assertions (`Assert.IsNotNull`, `Assert.IsTrue`, etc.)

**Run Commands:**
```bash
dotnet test                    # Run all tests
dotnet test --watch          # Watch mode (requires watch extension)
dotnet test --collect:"XPlat Code Coverage"  # Coverage
dotnet test DbfToolsTests     # Run specific project
```

**Coverage Tool:**
- coverlet.collector (Version 3.2.0) — see `DbfToolsTests/DbfToolsTests.csproj`

## Test File Organization

**Location:**
- Co-located in separate project: `DbfToolsTests/` directory
- Not alongside source code (separate test project)

**Naming:**
- Test class: `[ComponentName]Tests` — example: `DbfToolTests` for testing DbfTools library
- Test method: `Test[ActionBeing Tested]` — example: `TestReadDbf`
- Test fixtures: lowercase with underscore prefix or descriptive names (e.g., `sample.cs`)

**Structure:**
```
DbfToolsTests/
├── DbfToolsTests.csproj          # Test project configuration
├── GlobalUsings.cs               # Global using declarations
├── DbfToolTests.cs               # Test class
└── sample.cs                     # Test fixture/test data
```

## Test Structure

**Global Usings Pattern:**
- Location: `DbfToolsTests/GlobalUsings.cs`
- Content:
  ```csharp
  global using Microsoft.VisualStudio.TestTools.UnitTesting;
  ```
- Allows omitting `using` statements in individual test files

**Test Class Pattern:**
```csharp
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
```

**Patterns:**
- Classes marked with `[TestClass]` attribute
- Methods marked with `[TestMethod]` attribute
- No explicit setup/teardown shown (could use `[TestInitialize]` / `[TestCleanup]` if needed)
- Test method structure:
  1. Arrange: Set up test data/file path
  2. Act: Call method under test
  3. Assert: Verify results with Assert statements

## Mocking

**Framework:** None detected

**Current Approach:**
- Direct method calls without mocking
- Real DBF files used for testing (hardcoded path: `@"d:\sample.dbf"`)
- No mock objects or test doubles observed

**What to Mock (Recommendation):**
- File I/O operations could be mocked to avoid dependency on test data files
- BinaryReader/FileStream could be mocked for error scenarios
- Consider using Moq or similar for future tests

**What NOT to Mock:**
- Core parsing logic (should remain real)
- Type conversion and validation logic

## Fixtures and Factories

**Test Data:**
- Fixture class: `sample.cs` — defines structure matching expected DBF file
- Pattern from `DbfToolsTests/sample.cs`:
  ```csharp
  public class Sample
  {
      public int CUST_NO { get; set; }
      public string NAME { get; set; }
      public string STREET { get; set; }
      public string CITY { get; set; }
      public string STATE_PROV { get; set; }
      public string ZIP_PST_CD { get; set; }
      public string COUNTRY { get; set; }
      public string PHONE { get; set; }
      public DateTime FRST_CNTCT { get; set; }
      public object ASD { get; set; }
  }
  ```

**Location:**
- Test fixtures in test project: `DbfToolsTests/sample.cs`
- Uses database field names (UPPER_CASE with underscores): `CUST_NO`, `FRST_CNTCT`, etc.
- Mirrors DBF schema exactly for type matching in generic `ReadDbf<T>()` method

**Fixture Purpose:**
- Type parameter for `DbfReader.ReadDbf<Sample>(dbfFile)` — enables strongly-typed deserialization
- Maps DBF binary data to CLR types (int, string, DateTime, object)

## Coverage

**Requirements:** None explicitly configured

**Current State:**
- Coverage tool installed (coverlet.collector) but no percentage requirements detected
- No code coverage thresholds enforced in project

**View Coverage:**
```bash
dotnet test DbfToolsTests --collect:"XPlat Code Coverage"
# Look in: TestResults/[guid]/coverage.cobertura.xml
```

## Test Types

**Unit Tests:**
- Scope: Test individual public methods (e.g., `DbfReader.ReadDbf<T>()`)
- Approach: Direct method calls with real DBF file as input
- Example from `DbfToolTests.cs`:
  ```csharp
  [TestMethod]
  public void TestReadDbf()
  {
      string dbfFile = @"d:\sample.dbf";
      List<Sample> result = DbfReader.ReadDbf<Sample>(dbfFile);
      Assert.IsNotNull(result);
      Assert.IsTrue(result.Count > 0);
  }
  ```
- Validates: Non-null return, count > 0 (basic smoke test)

**Integration Tests:**
- Not explicitly separated from unit tests
- Could test `DbfReader` with `Sample` fixture to verify end-to-end deserialization
- No dedicated integration test class observed

**E2E Tests:**
- Not implemented
- Would require testing console apps (`DbfToCsv`, `Dbf2ClassGenerator`) with CLI argument handling
- Candidates: CLI help text, file I/O, CSV output correctness

## Common Patterns

**Assertion Pattern:**
```csharp
// Null checks
Assert.IsNotNull(result);

// Collection counts
Assert.IsTrue(result.Count > 0);

// Type verification (implicit via List<T>)
```

**Async Testing:**
- Not observed (no async methods in codebase)
- Would use `[TestMethod]` with `async Task` if needed

**Error Testing:**
- No error test cases observed
- Should test: file not found, invalid DBF format, empty DBF, corrupted data

**Test Data Management:**
- Test data external to project (hardcoded path `@"d:\sample.dbf"`)
- Risk: Tests fail if file missing or corrupted
- Better approach: Embed fixture data or generate programmatically

## Coverage Gaps

**High Priority:**
- **Error scenarios** (file not found, invalid DBF, corrupted header, empty records)
  - Files: `DbfTools/DbfReader.cs`, `DbfTools/DbfFieldReader.cs`
  - Current coverage: Only happy path tested
  - Risk: Errors logged but not validated; exit codes untested

- **CLI argument parsing**
  - Files: `Dbf2ClassGenerator/Program.cs`, `DbfToCsv/Program.cs`, options classes
  - Current coverage: None
  - Risk: Invalid arguments not handled correctly at runtime

- **Type conversion edge cases**
  - Files: `DbfTools/DbfReader.cs` (switch cases for C, D, F, L, N types)
  - Current coverage: Only basic happy path
  - Risk: Edge cases (invalid dates, malformed numbers) not validated

- **Data transformation correctness**
  - Files: `Dbf2ClassGenerator/Common.cs` (MapDbTypeToCSharpType)
  - Current coverage: None observed
  - Risk: Incorrect type mapping for edge cases

**Medium Priority:**
- **Batch processing**
  - Files: `Dbf2ClassGenerator/Tasks/BatchRun.cs`
  - Current coverage: None
  - Risk: Directory processing errors not caught

- **CSV output generation**
  - Files: `DbfToCsv/Program.cs`
  - Current coverage: None (integration only)
  - Risk: Malformed CSV or encoding issues

- **Property name case-insensitivity**
  - Files: `DbfTools/DbfReader.cs` (uses `BindingFlags.IgnoreCase`)
  - Current coverage: Not tested
  - Risk: Case matching behavior undefined in edge cases

**Low Priority:**
- **Verbose logging** (`--verbose` flag)
  - Files: `Dbf2ClassGenerator/Tasks/SingleRun.cs`, `Dbf2ClassGenerator/Tasks/BatchRun.cs`
  - Current coverage: None
  - Risk: Logging path not validated

## Test Infrastructure

**Project References:**
- Test project references `DbfTools/DbfTools.csproj` only
- Cannot directly test `Dbf2ClassGenerator` or `DbfToCsv` (different projects)
- To test those: Would need separate test projects or integration tests with CLI invocation

**Environment:**
- No test data embedded in project
- Requires external DBF file at hardcoded path
- Test data location: `@"d:\sample.dbf"` (system-dependent, not portable)

**Maintainability:**
- Single test method provides minimal coverage
- Adding new tests: Follow same pattern (Arrange/Act/Assert)
- Update `sample.cs` if testing new DBF schemas

---

*Testing analysis: 2026-07-13*
