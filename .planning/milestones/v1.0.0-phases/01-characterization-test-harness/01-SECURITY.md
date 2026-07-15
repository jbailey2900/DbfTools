---
phase: 01
slug: characterization-test-harness
status: verified
# threats_open = count of OPEN threats at or above workflow.security_block_on severity (the blocking gate)
threats_open: 0
asvs_level: 1
created: 2026-07-13
---

# Phase 01 — Security

> Per-phase security contract: threat register, accepted risks, and audit trail.

Register origin: authored at plan time. All 8 PLAN files (01-01 … 01-08) carried a
`<threat_model>` block; this document consolidates and verifies them against the
implementation. No retroactive STRIDE reconstruction was required.

---

## Trust Boundaries

| Boundary | Description | Data Crossing |
|----------|-------------|---------------|
| developer workstation → git history | The permanent, irreversible boundary — the one Phase 1 principally defends | Real Aloha POS records (PII: names, addresses, phones) |
| real Aloha POS tables (local disk) → test process | Untrusted-for-disclosure data enters the integration tests here | Real POS table contents |
| test process → local filesystem (temp dir) | `DbfFileBuilder` writes synthetic and deliberately-malformed fixtures | Synthetic DBF bytes |
| nuget.org → build | Four test-only package upgrades enter the build | Third-party binaries |
| DBF byte stream → `DbfReader.ReadDbf<T>()` record cursor | Plan 08 changed how many bytes are consumed per field | Field bytes (a wrong count silently corrupts every downstream field) |
| library → downstream consumer (Crossbow) | The Defect B fix changes returned values for tables with undeclared columns | Parsed record values |
| CI runner → test discovery | Integration tests must be excluded *before* execution, not after | Test selection |

---

## Threat Register

| Threat ID | Category | Component | Severity | Disposition | Mitigation | Status |
|-----------|----------|-----------|----------|-------------|------------|--------|
| T-01-01 | Information Disclosure | Real Aloha POS data reaching git history | high | mitigate | Three layered controls, each sufficient alone. (1) Path lives in `DBFTOOLS_ALOHA_PATH` — no file exists to `git add` (`DbfToolsTests/IntegrationTests.cs:29`). (2) `.gitignore:373-380` refuses `*.dbf`/`*.dbt`/`*.cdx`/`*.fpt`/`*.idx` with one explicit negation for synthetic `DbfToolsTests/sample.dbf`; `git ls-files` returns exactly that one tracked `.dbf`. (3) Integration tests assert on STRUCTURE only — row/column/descriptor counts, never a value literal (`IntegrationTests.cs:51-83`). | closed |
| T-01-SC | Tampering | NuGet installs (MSTest.TestAdapter, MSTest.TestFramework, Microsoft.NET.Test.Sdk, coverlet.collector) | high | mitigate | All four verified first-party (Microsoft / .NET Foundation) against `api.nuget.org` in RESEARCH.md § Package Legitimacy Audit. Versions pinned exactly, no floating ranges: `DbfToolsTests.csproj:13-16` — 18.7.0 / 4.3.2 / 4.3.2 / 10.0.1. | closed |
| T-01-11 | Tampering | Defect A/B fixes silently corrupting data by consuming the wrong byte count | high | mitigate | Fix (`0daae9c`) applied only AFTER the full by-value regression net from plans 02-07 existed (every field type, both reader paths, deleted records, min/max stats, edge cases, byte-flip offset sensitivity). Gate required every pre-existing test to pass unchanged. `DbfTools/Structs/` untouched since the initial commit — the load-bearing `Pack = 1` layouts were not modified. | closed |
| T-01-12 | Tampering | Reflection-by-name column mapping broken by a rename during the fix | high | mitigate | Plan 08 Task 1 forbade renaming any property, field, or type — a rename fails SILENTLY under `GetProperty(field.fieldName, IgnoreCase \| Public \| Instance)` with no compile error. The by-value fixtures from plans 03-05 are the detection mechanism and passed at the Task 1 gate. | closed |
| T-01-13 | Repudiation | Consumer-visible behavior change shipping undocumented, so Crossbow's cutover silently changes results | high | mitigate | Re-recorded in `01-08-SUMMARY.md:173-175` ("Consumer-Visible Behavior Change (Phase 7 / DOCS-02) — Reconfirmed") for Phase 7's migration note. Crossbow previously read misaligned garbage for undeclared columns; it now reads every declared column correctly. Documented as a live behavior change, not a no-op. | closed |
| T-01-02 | Tampering | Temp-file writes (`DbfFileBuilder.BuildToTempFile()` / `WriteToTempFile()`) | medium | mitigate | Filename ALWAYS generated internally from `Path.GetTempPath()` + `Guid.NewGuid()` (`DbfToolsTests/Fixtures/DbfFileBuilder.cs:151,163`). No caller-supplied path or filename fragment is accepted, so no `../` traversal is reachable from fixture code. Temp files deleted in `finally` / `[TestCleanup]`. | closed |
| T-01-08 | Information Disclosure | Integration test running in CI against an attacker- or misconfiguration-supplied path | medium | mitigate | CI never DISCOVERS these tests — `dotnet test --filter "TestCategory!=Integration"` excludes them at discovery time; `[TestCategory("Integration")]` applied at `IntegrationTests.cs:32,61`. The env var is naturally absent on a CI runner. Even if discovered, the test `Assert.Inconclusive`s rather than reading an arbitrary path. | closed |
| T-01-09 | Tampering | A future contributor "fixing" the Inconclusive path or dropping the category filter | medium | mitigate | Reasoning documented in-code (`IntegrationTests.cs:11-12`): the FILTER is the exclusion mechanism required by TEST-10; the Inconclusive is only a local-developer message. Phase 3's CI workflow (CI-01/02/03) will hardcode the filter, making a dropped tag fail visibly. | closed |
| T-01-04 | Tampering | Absolute filesystem path in a test (`d:\...`) | low | mitigate | Replaced with `AppContext.BaseDirectory`-relative resolution (`DbfToolTests.cs:15`). Grep for drive-letter paths across `DbfToolsTests/*.cs` returns nothing. The test can no longer read a machine-specific location outside the build output. | closed |
| T-01-03 | Denial of Service | Hostile/malformed DBF byte content | low | accept | ACCEPTED — see Accepted Risks Log R-01. | closed |
| T-01-05 | Tampering | Deliberately malformed DBF bytes (`FlipByte`, `OverrideRecordLen`) | low | accept | ACCEPTED — see Accepted Risks Log R-02. | closed |
| T-01-06 | Denial of Service | `DtDbfReader`'s non-exhaustive 'N' type inference (latent `DuplicateNameException`) | medium | accept | ACCEPTED — see Accepted Risks Log R-03. | closed |
| T-01-07 | Denial of Service | `DbfReader.ReadDbf<T>()` swallowing `OverflowException`, returning a partially-filled list | medium | accept | ACCEPTED — see Accepted Risks Log R-04. | closed |
| T-01-10 | Tampering | Zero-byte read on a mapped property with an unsupported type byte, silently corrupting every subsequent field | medium | accept | ACCEPTED — see Accepted Risks Log R-05. | closed |

*Status: open · closed · open — below high threshold (non-blocking)*
*Severity: critical > high > medium > low — only open threats at or above workflow.security_block_on (high) count toward threats_open*
*Disposition: mitigate (implementation required) · accept (documented risk) · transfer (third-party)*

---

## Accepted Risks Log

| Risk ID | Threat Ref | Rationale | Accepted By | Date |
|---------|------------|-----------|-------------|------|
| R-01 | T-01-03 | Fuzz testing and resource-limit guards are explicitly Out of Scope per REQUIREMENTS.md. PROJECT.md's threat model is trusted input from POS systems the author controls. Bounds-checking (Phase 2, API-04) is the agreed depth. | Jon Bailey (plan 01-01) | 2026-07-13 |
| R-02 | T-01-05 | Generating malformed input is the POINT of plan 03 (ROADMAP SC-2). The bytes never leave the test process's temp dir and are fed only to the library under test. Adversarial/fuzz fixtures beyond this one mutation test are Out of Scope. | Jon Bailey (plan 01-03) | 2026-07-13 |
| R-03 | T-01-06 | Known defect, PINNED as current behavior in `KnownDefectsTests.cs`, deliberately not fixed in Phase 1. Deferred to Phase 2 (API-03 `DbfFormatException`, API-04 bounds checks). Not exploitable under the trusted-input threat model. A passing pin is what makes the Phase 2 fix a controlled, verified change. | Jon Bailey (plans 01-04, 01-07) | 2026-07-13 |
| R-04 | T-01-07 | Pinned as CURRENT behavior in plan 05 (D-01), not fixed there. This is exactly the contract Phase 2's API-02 (exceptions propagate) and API-03 (`DbfFormatException`) replace. Accepting it now is what makes that a controlled, tested breaking change. | Jon Bailey (plan 01-05) | 2026-07-13 |
| R-05 | T-01-10 | Pinned in `KnownDefectsTests.cs` (Pin 4). The general fix (a read-and-discard `default` arm) is bounds-checking work scoped to Phase 2 (API-04); adding Memo ('M') SUPPORT is explicitly Out of Scope. Mitigated for the one real fixture by plan 02's removal of `Sample.ASD`, which leaves that column unmapped so the Defect B fix consumes its bytes. | Jon Bailey (plans 01-07, 01-08) | 2026-07-13 |

*Accepted risks do not resurface in future audit runs.*

---

## Security Audit Trail

| Audit Date | Threats Total | Closed | Open | Run By |
|------------|---------------|--------|------|--------|
| 2026-07-13 | 14 | 14 | 0 | /gsd-secure-phase (ASVS L1, grep-depth verification) |

---

## Sign-Off

- [x] All threats have a disposition (mitigate / accept / transfer)
- [x] Accepted risks documented in Accepted Risks Log
- [x] `threats_open: 0` confirmed
- [x] `status: verified` set in frontmatter

**Approval:** verified 2026-07-13

---

## Carry-Forward to Phase 2

Five accepted risks (R-01 … R-05) are all deferred to Phase 2's API hardening
(API-02 exception propagation, API-03 `DbfFormatException`, API-04 bounds checks).
Each is pinned by a currently-passing characterization test, so the Phase 2 change
that closes them will be visible as a deliberate test update rather than a silent
behavior drift. T-01-13's consumer-visible behavior change must reach Phase 7's
migration notes (DOCS-02).
