# Phase 5: Repo Restructure & Console Tool Modernization - Discussion Log

> **Audit trail only.** Do not use as input to planning, research, or execution agents.
> Decisions are captured in CONTEXT.md — this log preserves the alternatives considered.

**Date:** 2026-07-14
**Phase:** 5-repo-restructure-console-tool-modernization
**Areas discussed:** Repo layout, Packable boundary, Console tool TFMs, Publish profile + TOOLS-03 verification
**Mode:** advisor (research-backed comparison tables, 4 parallel research agents)

---

## Repo layout

| Option | Description | Selected |
|--------|-------------|----------|
| Stay flat + root props files | Delivers REPO-01..04 in full with zero path churn. Both required CI checks, the .slnf, the .gitignore fixture negation, and 3 ProjectReferences untouched. | ✓ |
| Move to src/ + tests/ | Matches large .NET OSS convention. ~15 renames plus rewriting the inputs of both required CI gates in the same PR. | |
| Flat now, move after v1.0.0 | Same as flat for Phase 5, but commits to a standalone mechanical git-mv PR later. | |

**User's choice:** Stay flat + root props files.
**Notes:** Research established that MSBuild has no concept of "src/ means packable" — `Directory.Build.props` discovery walks *up* from each project dir and stops at the first hit, so a root-level pair covers flat and src/ layouts identically. A `src/Directory.Build.props` would actually *shadow* the root file unless it re-imports via `GetPathOfFileAbove` — the move adds an import-chaining hazard rather than removing one. The move was assessed as decorative for a 4-project single-package repo, while charging real cost against the two required CI gates and the `.gitignore` `*.dbf` single-negation for the committed fixture.

---

## Packable boundary

| Option | Description | Selected |
|--------|-------------|----------|
| Default-deny + RED-first CI pack guard | IsPackable=false in Directory.Build.props, library opts in. Plus a solution-pack step in net48-smoke asserting exactly one DbfTools.*.nupkg, landed BEFORE the props change so it goes RED on today's 3 nupkgs. | ✓ |
| Default-deny, no CI guard | Props file sets the boundary but nothing verifies it. Criterion #1 ships unproven. | |
| Per-project IsPackable=false | Smallest diff, but fails open — the next project added is packable by default. | |

**User's choice:** Default-deny + RED-first CI pack guard.
**Notes:** Key finding — `dotnet pack DbfTools.sln` produces **three** `.nupkg` files today (library + both console Exe apps, which are packable by default), so the guard has a real red state to prove itself against. Research confirmed `IsPackable` is the complete knob (Pack/GenerateNuspec are gated on it; `PackAsTool`/`GeneratePackageOnBuild` are downstream). The guard belongs in `net48-smoke`, not `test`, because `test` only builds `DbfTools.CI.slnf` (which excludes the console apps). Also established that "pack by explicit path" (Phase 6) is *containment* while the solution-pack guard is *detection* — not redundant; they fail differently.

---

## Console tool TFMs

| Option | Description | Selected |
|--------|-------------|----------|
| Both → net10.0 | Current LTS (supported to Nov 2028). Forces DbfToolsTests' modern leg to net10.0 and updates CI's `-f net8.0` literal — 4 files, all mechanical. | ✓ |
| Both → net8.0 | Zero CI churn, one file. But net8.0 goes EOL 2026-11-10. | |
| Leave them split | Zero work, but this IS the status quo TOOLS-01 was written to fix. | |

**User's choice:** Both → net10.0.
**Notes:** The support calendar decided this: **.NET 8 End of Support is 2026-11-10** — four months out — so converging on net8.0 would mean converging on a TFM that dies inside this milestone's own lifetime. Confirmed the hard constraint: a net8.0 project cannot `ProjectReference` a net10.0 project (`NU1201`), so moving `Dbf2ClassGenerator` forces `DbfToolsTests`' modern leg to net10.0 as well. Accepted as a known mechanical cost rather than a surprise. The "net8.0 portability canary" is not meaningfully lost — net10.0 proves netstandard2.0 loads under modern .NET at least as well, and the load-bearing proof (net48) is untouched. Explicitly flagged: **do not rename the CI job ids** (`test`, `net48-smoke`) — `rulesets/master.json` matches them verbatim and a rename would silently un-gate master.

Option D (Dbf2ClassGenerator multi-targets to preserve a net8.0 test leg) was researched and rejected as over-engineering: it would test a binary you don't ship, which is the precise failure mode `GeneratorRoundTripTests` exists to prevent.

---

## Publish profile + TOOLS-03 verification

| Option | Description | Selected |
|--------|-------------|----------|
| Full cleanup + MSBuild guard + CI EXE smoke | Pubxml: trimmed=false + hazard comment + relative PublishDir + drop SelfContained override; delete inert FodyWeavers.xml. Fail-closed `<Error>` target. TOOLS-03 proven by a net48-smoke step running both EXEs against sample.dbf. | ✓ |
| Full cleanup + MSBuild guard, manual TOOLS-03 | Same pubxml fix, but tools verified by a manual local run with evidence in the SUMMARY. | |
| Minimal — flip the flag + comment only | Literally what TOOLS-02 asks. Leaves the hardcoded D:\ path and the SelfContained contradiction. | |

**User's choice:** Full cleanup + MSBuild guard + CI EXE smoke.
**Notes:** **A framing correction surfaced mid-discussion and was relayed to the user:** the trimming is NOT inert-by-contradiction. Publish-profile properties import *after* the csproj and win, so the pubxml's `SelfContained=true` beats the csproj's `false` — a profile publish today is self-contained *and trimmed*. (In .NET 8+, `PublishTrimmed=true` implies `SelfContained` regardless.) The only thing preventing silent data loss is that `DbfToCsv` happens to use the non-generic `DataTable` path.

Deleting the pubxml entirely (option A3) was researched and rejected because roadmap criterion #4 requires `PublishTrimmed=false` *and* the hazard note to live **inside** `FolderProfile.pubxml` — a deleted file can host neither.

The `<Error>` target add-on was adopted on the reasoning that *a comment cannot fail a build*, matching this repo's Phase 4 "guards, not prose" doctrine; it is fail-closed across pubxml, CLI, and the VS Publish button.

For TOOLS-03, an in-process MSTest approach was found to be **structurally blocked** (a net48/net10.0 test project cannot reference a net10.0 exe from the net48 leg, and pulling CsvHelper + CommandLineParser into the test project is real cost for peripheral tooling). Relaxing the win-x64 RID to reach the ubuntu `test` job was rejected as work that buys nothing. `net48-smoke` is already Windows, already builds the full solution, already has the 10.0.x SDK — the smoke lives there.

---

## Follow-up questions

### PublishDir destination

| Option | Description | Selected |
|--------|-------------|----------|
| Repo-relative `..\Publish\` | Keeps the existing Publish/ destination and muscle memory, without the machine-pinned absolute path. | ✓ |
| SDK default (`bin\Release\net10.0\win-x64\publish\`) | Most conventional, but the output moves. | |

**User's choice:** Repo-relative `..\Publish\`.

### Phase rename

| Option | Description | Selected |
|--------|-------------|----------|
| Rename to "Build Centralization & Console Tool Modernization" | Title matches what the phase actually does, now that the directory move is rejected. | ✓ |
| Leave the title alone | Requirements are what bind; title is cosmetic. | |

**User's choice:** Rename to "Build Centralization & Console Tool Modernization".
**Notes:** Recorded as D-13. The rename must go through `/gsd-phase` (not a hand-edit of ROADMAP.md) so ROADMAP.md and STATE.md stay in sync. The phase **directory slug stays** `05-repo-restructure-console-tool-modernization` — renaming it would desync gsd-tools path resolution mid-phase.

---

## Claude's Discretion

- Exact property set hoisted into `Directory.Build.props` (with the explicit constraint: do NOT hoist `TargetFramework(s)` — the four projects legitimately differ).
- Exact CPM version-pinning layout in `Directory.Packages.props`.
- Precise pwsh assertion code for the pack guard and the EXE smoke.
- Whether the `Publish/` output dir needs a `.gitignore` entry.

## Deferred Ideas

- **Refresh `.planning/codebase/*.md`** — all seven maps are pre-Phase-4 and now factually wrong (they still describe `DbfToolsNet/`, a net8.0 library, and `Options.cs` in the library). Discovered during the codebase scout; not this phase's job.
- **Tag-driven versioning / removing the hardcoded `AssemblyVersion` (1.0.0716.2252)** — Phase 6 (PKG-*).
- **A `src/` + `tests/` directory move** — rejected for this milestone; revisit as a standalone behavior-free `git mv` PR after v1.0.0 if the repo grows a second package, samples, or benchmarks.
- **`DbfToCsv` in-process unit tests** — D-12 gives it EXE-level smoke coverage only.
