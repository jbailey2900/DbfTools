---
phase: 1
slug: characterization-test-harness
status: approved
nyquist_compliant: true
wave_0_complete: false
created: 2026-07-13
---

# Phase 1 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | MSTest 4.3.2 (`MSTest.TestFramework` + `MSTest.TestAdapter`), Microsoft.NET.Test.Sdk 18.7.0, coverlet.collector 10.0.1 |
| **Config file** | `DbfToolsTests/DbfToolsTests.csproj` (classic VSTest mode — no `global.json` `test.runner`, `EnableMSTestRunner` unset) |
| **Quick run command** | `dotnet test DbfToolsTests --filter "TestCategory!=Integration"` |
| **Full suite command** | `dotnet test DbfToolsTests` |
| **Estimated runtime** | ~15 seconds (in-memory fixtures; no I/O beyond `sample.dbf`) |

---

## Sampling Rate

- **After every task commit:** Run `dotnet test DbfToolsTests --filter "TestCategory!=Integration"`
- **After every plan wave:** Run `dotnet test DbfToolsTests --filter "TestCategory!=Integration"`
- **Before `/gsd-verify-work`:** Full suite must be green
- **Max feedback latency:** 30 seconds

---

## Per-Task Verification Map

*Populated by gsd-planner from the PLAN.md task list. Every task must map to an automated command.*

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| 1-01-01 | 01 | 1 | TEST-09 | T-01-SC | Pinned package versions; no floating ranges; all 4 first-party (audited) | build config | `dotnet build DbfToolsTests/DbfToolsTests.csproj && test -f DbfToolsTests/bin/Debug/net8.0/sample.dbf` | ❌ W0 | ⬜ pending |
| 1-01-02 | 01 | 1 | TEST-01 | T-01-02 | `BuildToTempFile` generates its own GUID temp name; no caller-supplied path | build config | `dotnet build DbfToolsTests/DbfToolsTests.csproj` | ❌ W0 | ⬜ pending |
| 1-01-03 | 01 | 1 | TEST-01 | — | N/A | unit | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "FullyQualifiedName~DbfFileBuilderTests"` | ❌ W0 | ⬜ pending |
| 1-02-01 | 02 | 2 | TEST-08 | — | N/A | build config | `dotnet build DbfToolsTests/DbfToolsTests.csproj` + grep guard on `sample.cs` | ✅ exists, needs edit | ⬜ pending |
| 1-02-02 | 02 | 2 | TEST-08 | T-01-01, T-01-04 | No PII literal committed; no absolute machine path | unit/smoke | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "FullyQualifiedName~DbfToolTests"` | ✅ exists, needs edit | ⬜ pending |
| 1-03-01 | 03 | 2 | TEST-02, TEST-03 | T-01-01 | Fixture values synthetic, generated in code | unit | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "FullyQualifiedName~FieldTypeTests"` | ❌ W0 | ⬜ pending |
| 1-03-02 | 03 | 2 | TEST-03 | T-01-02, T-01-05 | Malformed bytes confined to GUID temp files | unit | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "FullyQualifiedName~OffsetSensitivityTests"` | ❌ W0 | ⬜ pending |
| 1-04-01 | 04 | 2 | TEST-04 | T-01-02 | GUID temp-file writes only | unit | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "FullyQualifiedName~DeletedRecordTests"` | ❌ W0 | ⬜ pending |
| 1-04-02 | 04 | 2 | TEST-05 | T-01-06 | Latent `DtDbfReader` crash deliberately not triggered here | unit | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "FullyQualifiedName~DataTableReaderTests"` | ❌ W0 | ⬜ pending |
| 1-05-01 | 05 | 2 | TEST-06 | — | N/A | unit | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "FullyQualifiedName~DbfFieldReaderTests"` | ❌ W0 | ⬜ pending |
| 1-05-02 | 05 | 2 | TEST-07 | T-01-07 | Swallowed-exception contract pinned, not fixed (Phase 2) | unit | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "FullyQualifiedName~EdgeCaseTests"` | ❌ W0 | ⬜ pending |
| 1-06-01 | 06 | 2 | TEST-10, TEST-11 | T-01-01, T-01-08, T-01-09 | Env-var path (no file to commit); category filter excludes at discovery; structure-only assertions | unit (excluded in CI) | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"` | ❌ W0 | ⬜ pending |
| 1-06-02 | 06 | 2 | TEST-11 | T-01-01 | `.gitignore` refuses `*.dbf`/`*.dbt`; exactly one tracked DBF | process (automated) | `git check-ignore -q some/other/aloha.dbf && ! git check-ignore -q DbfToolsTests/sample.dbf` | ✅ exists, needs edit | ⬜ pending |
| 1-07-01 | 07 | 2 | TEST-02 | — | N/A | unit (characterization) | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory=KnownDefects"` | ❌ W0 | ⬜ pending |
| 1-07-02 | 07 | 2 | TEST-02, TEST-03 | — | N/A | unit (characterization) | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory=KnownDefects"` | ❌ W0 | ⬜ pending |
| 1-07-03 | 07 | 2 | TEST-02 | T-01-06, T-01-10 | Both defects pinned green, deferred to Phase 2 | unit (characterization) | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"` | ❌ W0 | ⬜ pending |
| 1-08-01 | 08 | 3 | TEST-02 | T-01-11, T-01-12 | Struct layouts untouched; no rename; full regression net required to pass unchanged | unit (regression gate) | `git diff --exit-code DbfTools/Structs/ && dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration&TestCategory!=KnownDefects"` | ❌ W0 | ⬜ pending |
| 1-08-02 | 08 | 3 | TEST-02 | T-01-13 | Consumer-visible behavior change recorded for DOCS-02 | unit | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"` | ❌ W0 | ⬜ pending |
| 1-08-03 | 08 | 3 | TEST-02, TEST-03 | — | N/A | unit | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"` | ❌ W0 | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

**Coverage:** 19 tasks across 8 plans. Every task has an `<automated>` verify command. No 3 consecutive
tasks lack automated verification. All Wave 0 gaps are filled by plan 01 (wave 1), which every other plan
depends on.

---

## Wave 0 Requirements

- [ ] `DbfToolsTests/DbfFileBuilder.cs` — byte-exact DBF emitter, the harness all other tests depend on (TEST-01…TEST-07)
- [ ] `DbfToolsTests/DbfFileBuilderTests.cs` — proves the builder against a hand-authored hex-literal golden `byte[]` (breaks builder/parser circularity per D-03)
- [ ] MSTest 4.3.2 / Test.Sdk 18.7.0 / coverlet 10.0.1 package upgrade in `DbfToolsTests.csproj`

*No test framework install needed — MSTest is already present and only needs a version bump.*

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Real Aloha POS table parsing | TEST-11 | Requires real POS data that must never be committed (No-PII constraint) | Set `DBFTOOLS_ALOHA_PATH` to a local Aloha table directory, then run `dotnet test DbfToolsTests --filter "TestCategory=Integration"` |
| Clean-clone has no POS data tracked | TEST-11 | Requires inspecting a fresh clone's working tree | `git status` on a clean clone shows no POS data tracked |

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify or Wave 0 dependencies
- [x] Sampling continuity: no 3 consecutive tasks without automated verify
- [x] Wave 0 covers all MISSING references (plan 01, wave 1 — every other plan depends on it)
- [x] No watch-mode flags
- [x] Feedback latency < 30s
- [x] `nyquist_compliant: true` set in frontmatter

**Approval:** planner sign-off 2026-07-13 — 19/19 tasks mapped to an automated command.
