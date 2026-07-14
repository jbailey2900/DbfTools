---
phase: 5
slug: repo-restructure-console-tool-modernization
status: draft
nyquist_compliant: false
wave_0_complete: false
created: 2026-07-14
---

# Phase 5 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.
> Derived from `05-RESEARCH.md` § Validation Architecture.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | MSTest 4.3.2 (`MSTest.TestFramework` + `MSTest.TestAdapter`), `Microsoft.NET.Test.Sdk` 18.7.0, `coverlet.collector` 10.0.1 — unchanged by this phase; only the *location* of their versions moves to `Directory.Packages.props` |
| **Config file** | `DbfToolsTests/DbfToolsTests.csproj` (no separate runsettings file exists) |
| **Quick run command** | `dotnet build DbfTools.sln -c Release` (fast structural check — catches NU1201, missing `IsPackable`, broken CPM references immediately) |
| **Full suite command** | `dotnet test DbfTools.CI.slnf -c Release -f net10.0 --filter "TestCategory!=Integration"` **plus** `dotnet test DbfToolsTests/DbfToolsTests.csproj -c Release -f net48 --filter "TestCategory!=Integration"` — both TFM legs must be green |
| **Estimated runtime** | ~90 seconds (build ~25s; both test legs ~60s) |

---

## Sampling Rate

- **After every task commit:** Run `dotnet build DbfTools.sln -c Release`
- **After every plan wave:** Run the full suite (both TFM legs) plus the new pack-guard and EXE-smoke steps once they land
- **Before `/gsd-verify-work`:** Full suite green on both legs; all five roadmap success criteria reproduced from a fresh clone — this is a brownfield build-config phase, so "fresh clone builds and packs correctly" IS the phase gate
- **Max feedback latency:** 90 seconds

---

## Per-Task Verification Map

> Task IDs are assigned by the planner. This map is keyed by requirement; the planner MUST
> attach each row's automated command to the task that implements it.

| Requirement | Behavior | Test Type | Automated Command | File Exists | Status |
|-------------|----------|-----------|-------------------|-------------|--------|
| REPO-01 | `Directory.Build.props` exists at root and is honored by every project | build-config | `dotnet build DbfTools.sln -c Release` succeeds; no per-project TFM override silently hoisted | ❌ W0 | ⬜ pending |
| REPO-02 | No `.csproj` carries an inline `PackageReference Version=`; CPM active | build-config | `git grep -n 'PackageReference.*Version=' -- '*.csproj'` returns zero matches; `dotnet restore DbfTools.sln` succeeds under `ManagePackageVersionsCentrally=true` | ❌ W0 | ⬜ pending |
| REPO-03 | Console apps reference the library via `ProjectReference`, never `PackageReference` | build-config | `git grep -n 'PackageReference Include="DbfTools"'` returns zero matches | ❌ W0 | ⬜ pending |
| REPO-04 | Exactly one packable project | integration (CI) | `dotnet pack DbfTools.sln -c Release --no-build -o artifacts/packguard` → exactly 1 `.nupkg`, named `DbfTools.*` | ❌ W0 (**RED-first**) | ⬜ pending |
| TOOLS-01 | Both console tools build on one consistent, current TFM via `ProjectReference` | build | `dotnet build DbfTools.sln -c Release` succeeds; `TargetFramework` is `net10.0` in both console `.csproj` | ❌ W0 | ⬜ pending |
| TOOLS-02 | `PublishTrimmed=false`; hazard documented; fail-closed guard present | build-config + negative test | `dotnet publish DbfToCsv/DbfToCsv.csproj -c Release -p:PublishTrimmed=true` MUST fail with the `BanPublishTrimmed` error text; default publish (no override) MUST succeed | ❌ W0 (**RED-first**) | ⬜ pending |
| TOOLS-03 | Both tools run end-to-end against a real DBF file and produce correct output | integration (EXE-level, CI) | Run built `DbfToCsv.exe` and `Dbf2ClassGenerator.exe` against `DbfToolsTests/sample.dbf`; assert row count + specific cell values in the produced CSV/class output (never byte-equality) | ❌ W0 | ⬜ pending |
| (regression) | Every Phase 1–3 test still green from the new paths | regression | `dotnet test DbfTools.CI.slnf -f net10.0` (TRX floor 70); `dotnet test DbfToolsTests/DbfToolsTests.csproj -f net48` (TRX floor 65) | ✅ exists — only the `-f` / TRX-filename literals change | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] **Pack-guard CI step** in the `net48-smoke` job — must land **RED-first** against the empirically reproduced three-`.nupkg` baseline (`DbfTools`, `DbfToCsv`, `Dbf2ClassGenerator`), BEFORE `Directory.Build.props` / `IsPackable` defaults land (D-05, D-06)
- [ ] **`BanPublishTrimmed` MSBuild `<Target>`** in `DbfToCsv.csproj` — proven RED-first by forcing `-p:PublishTrimmed=true` and observing the `<Error>` fire, then reverting (D-11)
- [ ] **EXE smoke step** in the `net48-smoke` job — no existing test exercises `DbfToCsv.exe` at all (this is its first-ever coverage); `Dbf2ClassGenerator` has partial coverage via `GeneratorRoundTripTests` but not at the EXE level (D-12)
- [ ] **Inline-version grep check** — confirm zero `PackageReference ... Version=` remain outside `Directory.Packages.props`; not currently asserted anywhere

*No gaps around MSTest/coverlet infrastructure itself — that is Phase 1–3's completed work, reused unchanged.*

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Fresh-clone reproduction | (phase gate) | Requires a clean working tree on a machine without local build state; cannot be asserted from inside the repo being modified | Clone to a fresh directory, run `dotnet build DbfTools.sln -c Release`, `dotnet test`, and `dotnet pack DbfTools/DbfTools.csproj -c Release` — all must succeed with no manual DLL steps |

---

## Validation Sign-Off

- [ ] All tasks have an `<automated>` verify or a Wave 0 dependency
- [ ] Sampling continuity: no 3 consecutive tasks without an automated verify
- [ ] Wave 0 covers all ❌ MISSING references above
- [ ] The two RED-first guards (pack-guard, `BanPublishTrimmed`) are proven RED before the fix lands
- [ ] No watch-mode flags
- [ ] Feedback latency < 90s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
