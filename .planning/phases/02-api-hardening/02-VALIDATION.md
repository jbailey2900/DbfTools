---
phase: 2
slug: api-hardening
status: draft
nyquist_compliant: false
wave_0_complete: false
created: 2026-07-13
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

| Req | Behavior | Test Type | Automated Command | File Exists |
|-----|----------|-----------|-------------------|-------------|
| API-01 | `DbfFieldReader.ReadDbf()` returns `List<FieldDescriptor>`; no `ArrayList` remains in the library | unit | `dotnet test --filter "FullyQualifiedName~DbfFieldReaderTests"` | ✅ rewrite casts in `DbfToolsTests/DbfFieldReaderTests.cs` |
| API-02 | `ReadDbf<T>()` propagates errors to the caller instead of printing and returning empty | unit | `dotnet test --filter "FullyQualifiedName~EdgeCaseTests|FullyQualifiedName~KnownDefectsTests"` | ✅ rewrite `EdgeCaseTests.cs` `BoundaryNumerics_…` (currently pins the swallow) |
| API-03 | Malformed input throws `DbfFormatException`, distinctly from a zero-record file returning empty | unit | `dotnet test --filter "FullyQualifiedName~DbfFormatExceptionTests"` | ❌ **Wave 0** — new file |
| API-04 | Bounds-checked reads: truncated / offset-corrupt input throws rather than reading garbage | unit | `dotnet test --filter "FullyQualifiedName~DbfFormatExceptionTests|FullyQualifiedName~OffsetSensitivityTests"` | ⚠️ `OffsetSensitivityTests.cs` exists but must be **rewritten** (Pitfall 2) |
| API-04 (Pin 3/4) | `DtDbfReader` 'N' type-inference no longer crashes; Pin 4 now throws | unit | `dotnet test --filter "FullyQualifiedName~KnownDefectsTests"` | ✅ rewrite `Pin3_…` / `Pin4_…` in place |
| API-05 | No `CommandLineParser` / `Options.cs` in the library; both console tools still build | build + smoke | `dotnet build DbfTools.sln` | N/A — build-level |
| API-06 | Zero nullable warnings under `<Nullable>enable</Nullable>` | build | `dotnet build DbfTools/DbfTools.csproj -v:q` → no `warning CS8` | N/A — build-level |
| API-07 | Public surface minimal; `[InternalsVisibleTo]` present for the 3 in-repo consumers | build | `dotnet build DbfTools.sln` (fails if a consumer can't see an `internal` type it needs) | N/A — build-level |
| API-08 | XML docs on every public member; zero CS1591 | build | `dotnet build DbfTools/DbfTools.csproj -v:q` → no `warning CS1591` | N/A — build-level |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `DbfToolsTests/DbfFormatExceptionTests.cs` — **NEW**. One test per `DbfFormatReason` member, covering API-03 / API-04 throw cases. Built entirely from `DbfFileBuilder`'s existing escape hatches (`OverrideHeaderLen`, `OverrideRecordLen`, `OverrideNumRecords`, `FlipByte`) — no new fixture infrastructure needed.
- [ ] `DbfToolsTests/OffsetSensitivityTests.cs` — **REWRITE**, not new. Both existing `Assert.AreNotEqual` assertions become `Assert.ThrowsExactly<DbfFormatException>` once the bounds-check bundle lands.
- [ ] `DbfToolsTests/KnownDefectsTests.cs` — **REWRITE** Pin 3 and Pin 4 in place: same fixture bytes, corrected expectations (the established pattern from Phase 1's Defect A/B fixes).
- [ ] `DbfToolsTests/EdgeCaseTests.cs` — **REWRITE** `BoundaryNumerics_MaxFitAndNegativeParseCorrectly_OverflowSilentlyTruncatesTheRead` once the swallow is removed. See Open Design Point below.
- [x] No test framework installation needed — MSTest 4.3.2 already in place from Phase 1.

### Open Design Point (planner must resolve)

When the exception swallow is removed, an `int.Parse` overflow on a numeric field currently
truncates silently. Should it propagate as an **unwrapped `OverflowException`**, or be wrapped
as a `DbfFormatException`?

- The exception-design decision reserves `DbfFormatException` for "bytes don't parse as valid DBF."
- The bounds-check decisions scope throwing to **binary-structure integrity**, not value-range validation, and explicitly rule out elaborate format validation.
- **Research recommendation:** propagate unwrapped `OverflowException` — it is a value-conversion
  error, not a structural format defect. The planner may decide otherwise, but must decide
  explicitly and pin the choice in a test.

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Crossbow (net48) still consumes the library after the breaking rename | Milestone core value | Crossbow lives in a separate repo, not buildable from this solution | Deferred to the packaging phase — not a Phase 2 gate |

*All Phase 2 behaviors have automated verification (unit tests for API-01 → API-04, build assertions for API-05 → API-08).*

---

## Validation Sign-Off

- [ ] All tasks have an `<automated>` verify command or a Wave 0 dependency
- [ ] Sampling continuity: no 3 consecutive tasks without an automated verify
- [ ] Wave 0 covers all ❌ / ⚠️ references above
- [ ] Build-level requirements (API-05 → API-08) verified by build output, not by `dotnet test`
- [ ] No watch-mode flags
- [ ] Feedback latency < 30s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
