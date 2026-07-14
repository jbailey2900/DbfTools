---
phase: 2
slug: api-hardening
status: audited
nyquist_compliant: true
wave_0_complete: true
created: 2026-07-13
audited: 2026-07-13
---

# Phase 2 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.
> Derived from `02-RESEARCH.md` § Validation Architecture.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | MSTest 4.3.2 (`MSTest.TestFramework` / `MSTest.TestAdapter`), classic VSTest mode |
| **Config file** | `DbfToolsTests/DbfToolsTests.csproj` (no separate runner config, no `global.json`) |
| **Quick run command** | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"` |
| **Full suite command** | `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"` + `dotnet build DbfTools.sln` |
| **Estimated runtime** | ~20 seconds (34-test Phase 1 baseline + new format-exception tests) |

**Note:** this phase has two distinct validation signals. Behavioral requirements (API-01 → API-04)
are proven by MSTest. Contract requirements (API-05 → API-08) are proven at **build** time — zero
`CS8xxx` nullable warnings, zero `CS1591` doc warnings, no `CommandLineParser` reference, and a
solution-wide green build across all 5 projects. A task that only runs `dotnet test` does NOT
validate API-05 → API-08.

---

## Sampling Rate

- **After every task commit:** `dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"` — must stay at or above the Phase 1 baseline of 34 passing tests (adjusted for the Pin 3 / Pin 4 rewrites and any new `DbfFormatExceptionTests` additions) — **plus** `dotnet build DbfTools.sln` for the warning-count and solution-green check.
- **After every plan wave:** Full suite + explicit warning-count check:
  `dotnet build DbfTools/DbfTools.csproj -v:q 2>&1 | grep -c "warning CS"` must return `0`.
- **Before `/gsd-verify-work`:** Full suite green, zero build warnings, `dotnet build DbfTools.sln` green across all 5 projects.
- **Max feedback latency:** ~30 seconds (test + solution build).

---

## Per-Task Verification Map

| Req | Behavior | Test Type | Automated Command | Status (audited 2026-07-13) |
|-----|----------|-----------|-------------------|-----------------------------|
| API-01 | `DbfFieldReader.ReadDbf()` returns `List<FieldDescriptor>`; no `ArrayList` remains in the library | unit | `dotnet test --filter "FullyQualifiedName~DbfFieldReaderTests"` | ✅ COVERED — `DbfFieldReaderTests.cs` green; zero `ArrayList` in `DbfTools/` |
| API-02 | `ReadDbf<T>()` propagates errors to the caller instead of printing and returning empty | unit | `dotnet test --filter "FullyQualifiedName~EdgeCaseTests|FullyQualifiedName~KnownDefectsTests"` | ✅ COVERED — whole-read swallow gone; `EdgeCaseTests.cs` rewritten |
| API-03 | Malformed input throws `DbfFormatException`, distinctly from a zero-record file returning empty | unit | `dotnet test --filter "FullyQualifiedName~DbfFormatExceptionTests"` | ✅ COVERED — `DbfFormatExceptionTests.cs` created, 22 tests over all 8 `DbfFormatReason` members |
| API-04 | Bounds-checked reads: truncated / offset-corrupt input throws rather than reading garbage | unit | `dotnet test --filter "FullyQualifiedName~DbfFormatExceptionTests|FullyQualifiedName~OffsetSensitivityTests"` | ✅ COVERED — record-stride case now `ThrowsExactly<DbfFormatException>` (`OffsetSensitivityTests.cs:89`). See scope note below. |
| API-04 (Pin 3/4) | `DtDbfReader` 'N' type-inference no longer crashes; Pin 4 now throws | unit | `dotnet test --filter "FullyQualifiedName~KnownDefectsTests"` | ✅ COVERED — `Pin3_Fixed_…` ×2 and `Pin4_Fixed_…ThrowsDbfFormatException` |
| API-05 | No `CommandLineParser` / `Options.cs` in the library; both console tools still build | build + smoke | `dotnet build DbfTools.sln` | ✅ COVERED — `DbfTools.csproj` has zero `PackageReference`; solution builds 0 errors |
| API-06 | Zero nullable warnings under `<Nullable>enable</Nullable>` | build | `dotnet build DbfTools/DbfTools.csproj -v:q` → no `warning CS8` | ✅ COVERED — 0 `warning CS` in the library, reached *without* suppression (zero `#pragma`/`NoWarn`/`!`) |
| API-07 | Public surface minimal; `[InternalsVisibleTo]` present for the in-repo consumers | build | `dotnet build DbfTools.sln` (fails if a consumer can't see an `internal` type it needs) | ✅ COVERED — structs `internal`; friend list is **2** consumers (`DbfToolsTests`, `Dbf2ClassGenerator`) — the `DbfToCsv` grant was revoked by WR-12, so the drafted "3 in-repo consumers" is superseded |
| API-08 | XML docs on every public member; zero CS1591 | build | `dotnet build DbfTools/DbfTools.csproj -v:q` → no `warning CS1591` | ✅ COVERED — 0 `CS1591`; `<exception>` docs on both entry points incl. the non-throwing zero-record case |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

### Scope note — the one surviving `Assert.AreNotEqual` (API-04)

The draft above called for **both** `AreNotEqual` assertions in `OffsetSensitivityTests.cs` to become
`ThrowsExactly`. Only one did, and that is the **correct** outcome, not an unfinished rewrite.

`OffsetSensitivityTests.cs:141` deliberately still asserts *divergence* rather than a throw. That case
corrupts a field-length **descriptor** byte while leaving `header.recordLen` intact, so the record buffer
is still read at its true, header-declared length — no read comes up short, and nothing to bounds-check
fires. The misalignment happens entirely *inside* an already-bounded buffer, and per-field bounds-checking
within a record buffer is explicitly out of scope per D-07. The test carries an in-code comment saying so.
**Do not "finish the job" by adding a throw here** — doing so would exceed the agreed bounds-check depth.

---

## Wave 0 Requirements

- [x] `DbfToolsTests/DbfFormatExceptionTests.cs` — **NEW**. Created; 22 tests covering all 8 `DbfFormatReason` members across the API-03 / API-04 throw cases, including a `[Timeout(5000)]` guard on the missing-terminator infinite-loop case and an explicit zero-record-vs-truncated distinctness test.
- [x] `DbfToolsTests/OffsetSensitivityTests.cs` — **REWRITTEN**. The record-stride case now asserts `ThrowsExactly<DbfFormatException>` (`:89`). The content-offset case correctly remains a divergence assertion — see the Scope note above.
- [x] `DbfToolsTests/KnownDefectsTests.cs` — **REWRITTEN** in place: `Pin3_Fixed_…` (×2) and `Pin4_Fixed_…ThrowsDbfFormatException`, same fixture bytes, corrected expectations.
- [x] `DbfToolsTests/EdgeCaseTests.cs` — **REWRITTEN**. `BoundaryNumerics_OverflowingValue_PropagatesUnwrappedOverflowException` (`:206`) pins the resolved design point.
- [x] No test framework installation needed — MSTest 4.3.2 already in place from Phase 1.

### Open Design Point — RESOLVED

> When the exception swallow is removed, should an `int.Parse` overflow on a numeric field propagate as
> an **unwrapped `OverflowException`**, or be wrapped as a `DbfFormatException`?

**Resolved as recommended: propagate unwrapped `OverflowException`.** It is a value-conversion error,
not a structural format defect, so it stays outside `DbfFormatException`'s contract ("bytes don't parse
as valid DBF"). The choice is pinned by
`EdgeCaseTests.BoundaryNumerics_OverflowingValue_PropagatesUnwrappedOverflowException` (`:206`), which
asserts `ThrowsExactly<OverflowException>` — so a future decision to start wrapping it would fail loudly
rather than drift.

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Crossbow (net48) still consumes the library after the breaking rename | Milestone core value | Crossbow lives in a separate repo, not buildable from this solution | Deferred to the packaging phase — not a Phase 2 gate |

*All Phase 2 behaviors have automated verification (unit tests for API-01 → API-04, build assertions for API-05 → API-08).*

---

## Validation Sign-Off

- [x] All tasks have an `<automated>` verify command or a Wave 0 dependency
- [x] Sampling continuity: no 3 consecutive tasks without an automated verify
- [x] Wave 0 covers all ❌ / ⚠️ references above — every Wave 0 item landed
- [x] Build-level requirements (API-05 → API-08) verified by build output, not by `dotnet test`
- [x] No watch-mode flags
- [x] Feedback latency < 30s — measured: tests 0.34s, solution build 2.7s
- [x] `nyquist_compliant: true` set in frontmatter

**Approval:** signed off 2026-07-13

---

## Validation Audit 2026-07-13

| Metric | Count |
|--------|-------|
| Requirements audited | 9 (API-01 → API-08, incl. the Pin 3/4 sub-case) |
| COVERED | 9 |
| PARTIAL | 0 |
| MISSING | 0 |
| Gaps found | 0 |
| Resolved | 0 (none to resolve) |
| Escalated | 0 |

**Evidence executed at audit time (not taken from SUMMARY claims):**

| Check | Result |
|-------|--------|
| `dotnet test DbfToolsTests/DbfToolsTests.csproj` | **75 passed, 0 failed, 2 skipped** (77 total, 339 ms) |
| `dotnet build DbfTools/DbfTools.csproj -v:q` → `grep -c "warning CS"` | **0** |
| `dotnet build DbfTools.sln` | **0 errors**, 12 warnings |

The 2 skips are the real-Aloha-table integration tests, gated on an uncommitted local fixture —
expected, and consistent with the "No PII in git" constraint.

**On the 12 solution-level warnings:** none are in `DbfTools`. They are `DbfToolsNet/DbfReader.cs`
(1 × CS0219, legacy net48 tree), `Dbf2ClassGenerator/Options/*` (5 × CS8618 on option classes), and
`DbfToolsTests/sample.cs` (6 × CS8618 on the fixture model). API-06 and API-08 scope the zero-warning
bar to the **library** (`dotnet build DbfTools/DbfTools.csproj`), which is at 0. Not a Phase 2 regression
and not a gate failure — but these are the next tree to clean if the bar is ever raised solution-wide.

No auditor spawn was required: gap analysis found zero MISSING and zero PARTIAL requirements, so
`gsd-nyquist-auditor` had nothing to fill.
