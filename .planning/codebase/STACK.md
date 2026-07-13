# Technology Stack

**Analysis Date:** 2026-07-13

## Languages

**Primary:**
- C# 12+ (.NET 8.0, .NET 10.0) — Core library and console applications

**Secondary:**
- VB.NET — Legacy .NET Framework 4.8 compatibility library (`DbfToolsNet`)
- C# - Mixed with VB.NET project structure (historical artifact)

## Runtime

**Environment:**
- .NET 8.0 — `DbfTools`, `Dbf2ClassGenerator`, `DbfToolsTests`
- .NET 10.0 — `DbfToCsv` (latest stable)
- .NET Framework 4.8 — `DbfToolsNet` (legacy compatibility)

**Platform Target:**
- x64 primary (specified in most projects)
- Windows-specific (console applications)

**Package Manager:**
- NuGet
- Lockfile: Implicit (`.csproj` PackageReference entries)

## Frameworks

**Core:**
- .NET SDK (Microsoft.NET.Sdk) — Modern build system for C# projects
- System.Data — DataTable support for DBF-to-relational mapping
- System.Runtime.InteropServices — P/Invoke for memory marshalling (GCHandle, Marshal operations)

**Testing:**
- MSTest 2.2.10 — Unit testing framework
- Microsoft.NET.Test.Sdk 17.5.0 — Test infrastructure
- coverlet.collector 3.2.0 — Code coverage collection

**Build/Dev:**
- Costura.Fody 6.2.0 — IL weaving for embedding dependencies in DbfToCsv output

## Key Dependencies

**Critical:**
- `CommandLineParser` 2.9.1 — Command-line argument parsing for all console applications (`DbfTools`, `Dbf2ClassGenerator`, `DbfToCsv`)
- `CsvHelper` 33.1.0 — CSV file writing for `DbfToCsv` application

**Build/Packaging:**
- `Costura.Fody` 6.2.0 — Embeds dependencies into single executable for `DbfToCsv`

## Configuration

**Environment:**
- Command-line arguments only (no configuration files)
- No appsettings.json, no environment variables
- Options parsed via CommandLine library attributes in:
  - `DbfToCsv/Program.cs` — Input/Output file paths
  - `Dbf2ClassGenerator/Options/` — Single/Batch operation modes

**Build:**
- Project files: `.csproj` (SDK-style)
- Publish profile: `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml`
  - Target: Local filesystem (FileSystem protocol)
  - Framework: net10.0
  - RuntimeIdentifier: win-x64
  - SelfContained: true
  - PublishSingleFile: true
  - PublishTrimmed: true

**Obfuscation/Protection:**
- Reactor (.nrproj) — Configured for `DbfTools.dll` protection
  - Location: `DbfTools.nrproj`
  - Compression: enabled
  - Obfuscation: enabled (control flow level 9)
  - String encryption: enabled (all strings)
  - Code signing certificate configured (legacy)

## Platform Requirements

**Development:**
- Visual Studio 2022 (indicated by .nrproj format and .vs folder)
- .NET 10.0 SDK (for building DbfToCsv)
- .NET 8.0 SDK (for building DbfTools, Dbf2ClassGenerator)
- NuGet package restoration

**Production:**
- Windows x64 platform (win-x64 runtime identifier)
- Self-contained deployments include .NET runtime
- No additional system dependencies beyond .NET runtime (single-file publish)

---

*Stack analysis: 2026-07-13*
