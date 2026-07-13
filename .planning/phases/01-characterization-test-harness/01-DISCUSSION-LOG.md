# Phase 1: Characterization Test Harness - Discussion Log

> **Audit trail only.** Do not use as input to planning, research, or execution agents.
> Decisions are captured in CONTEXT.md — this log preserves the alternatives considered.

**Date:** 2026-07-13
**Phase:** 1-Characterization Test Harness
**Areas discussed:** Broken-behavior policy, DbfFileBuilder design, Offset-sensitivity proof, MSTest upgrade + CI gating, 'T' coverage split, Sample.ASD, Fix scope
**Mode:** advisor (research-backed comparison tables; 4 parallel research agents, calibration tier `standard`)

---

## Precondition: defects found during the codebase scout

Two real parser defects were surfaced BEFORE any question was asked. They reframed the entire
discussion, because Phase 1's roadmap success criterion #1 is unsatisfiable against them:

- **Defect A** — `DbfReader.cs:80-190`: the field-type `switch` has no `'T'` case. A timestamp field
  consumes zero bytes, misaligning every subsequent field. `DtDbfReader.cs:145` handles `'T'` fine.
- **Defect B** — `DbfReader.cs:73-76`: `if (property == null) continue;` skips before reading the
  field's bytes, so any unmapped DBF column misaligns everything after it.

---

## Broken-behavior policy

| Option | Description | Selected |
|--------|-------------|----------|
| Pin actual, label defects | Pin today's real behavior → Phase 1 ends green; the two defect cases go in a `KnownDefects` category with names/comments tying them to the fix. | ✓ |
| Assert correct behavior | Fixtures encode what the parser SHOULD do; Phase 1 ends with known-red tests as an executable spec for Phase 2. | |
| Pin actual, no labels | Pure characterization snapshot, no special-casing; Phase 2 failures arrive with no context. | |

**User's choice:** Pin actual, label defects (the recommendation)
**Notes:** Research grounded this in Michael Feathers' characterization-testing guidance — pin what
the code *actually does*, and where you already know a pinned value is wrong, say so in the test
rather than pretending otherwise. Decisive factor: Phase 1's entire purpose is to be a GREEN
regression net for Phase 2 to break against; asserting correct behavior would have it end red by
design, breaking its own definition of done and making a real authoring mistake indistinguishable
from an expected-defect failure.

---

## DbfFileBuilder design

The crux presented was the **bootstrap problem**: if the builder computes header lengths, offsets,
the `0x0D` terminator and record stride itself, a bug in the BUILDER yields a file the equally-wrong
parser happily reads — the test passes while both are wrong.

| Option | Description | Selected |
|--------|-------------|----------|
| Fluent + hex golden seed | Fluent builder; one small hand-authored hex-literal file, verifiable by eye against the spec, pins the builder's output. No new deps. | ✓ |
| Fluent + pin vs sample.dbf | Validate builder output against the committed real `sample.dbf`. | |
| Fluent + third-party reader | Validate with an independent OSS DBF reader (NDbfReader/DbfDataReader). | |
| No builder, hand-author bytes | Every fixture is a raw hex literal. | |

**User's choice:** Fluent + hex golden seed (the recommendation)
**Notes:** `sample.dbf` was rejected as the oracle specifically because its byte layout has never
been audited — expectations reverse-engineered from it would reuse the same possibly-wrong
assumptions as the parser, leaving the circularity intact. The third-party-reader option was
genuinely independent but rejected as a new dependency in a milestone explicitly trying to reduce
moving parts. Two riders were attached and accepted: the builder needs **escape hatches** for
emitting deliberately malformed files (Phase 2 needs the same tool for its `DbfFormatException`
fixtures), and it stays in-memory with a build-to-temp-file convenience — because `ReadDbf<T>()`
takes a path, not a stream, and adding a stream overload is Phase 2 API work.

---

## Offset-sensitivity proof (success criterion #2)

| Option | Description | Selected |
|--------|-------------|----------|
| Mutation test + discipline | Permanent test flips a byte in a known-good fixture, asserts the result differs (`AreNotEqual`, not a pinned garbage value). Plus a documented heterogeneous/non-sentinel fixture-data rule. | ✓ |
| Mutation test only | The corruption test lands, but no documented fixture-data rule. | |
| Discipline + one-time proof | No permanent test; corrupt, observe red, revert, record in the verification doc. | |
| Stryker.NET | Real mutation-testing tooling over the parser. | |

**User's choice:** Mutation test + discipline (the recommendation)
**Notes:** The criterion's own wording — "causes a test to FAIL" — describes an executable check, so
doc-only options couldn't satisfy it alone. Stryker.NET was rejected as disproportionate: it targets
*source-level* mutants rather than fixture-byte corruption (an indirect proxy), runs 30+ minutes,
adds a CI dependency before CI exists (Phase 3), and the project had already rejected gameable
blanket quality gates. `AreNotEqual` was chosen over pinning the exact garbage value, because
pinning couples the test to incidental byte layout. Accepted known churn: Phase 2's bounds checks
make corruption *throw*, so this test gets rewritten there — anticipated, not brittle.

---

## MSTest upgrade + CI gating

| Option | Description | Selected |
|--------|-------------|----------|
| MSTest 4.x + category + env var | MSTest 4.x (net462 floor covers Phase 3's net48 project), classic `Microsoft.NET.Sdk` csproj shape. `[TestCategory("Integration")]` + `--filter "TestCategory!=Integration"`; Aloha path via `DBFTOOLS_ALOHA_PATH` env var. | ✓ |
| MSTest 3.x instead | Smaller diff from 2.2.10; contradicts TEST-09's explicit 4.x. | |
| 4.x + .runsettings for both | Centralize filter and path in `.runsettings` / gitignored `TestRunParameters`. | |

**User's choice:** MSTest 4.x + category + env var (the recommendation)
**Notes:** Deciding constraint for the version: MSTest 4.x's floor is **net462**, so Phase 3's net48
test project is covered by the same line — TEST-09's "4.x" is accurate, not stale. A strong "don't"
was flagged and accepted: do **not** adopt the terse `<Project Sdk="MSTest.Sdk">` shape, which
defaults to Microsoft.Testing.Platform and changes `dotnet test --filter` to `dotnet test -- --filter`,
complicating the net48 story Phase 3's CI matrix depends on. The env var beat all file-based options
for the Aloha path on a structural argument: given TEST-11 (no POS data EVER committed; git history
is permanent), an env var *cannot* be committed — there is no file to gitignore and none to
accidentally `git add -f`. Claude flagged that the researcher's quoted versions (adapter 4.3.0 /
framework 4.2.3) have an odd split and must be re-verified against the live feed at plan time rather
than trusted.

---

## Follow-up: 'T' coverage split

Raised because "pin actual behavior" made roadmap success criterion #1 (all of N, C, D, F, L, T
asserted via `ReadDbf<T>()`) literally unsatisfiable — `ReadDbf<T>()`'s actual behavior for a `'T'`
field is silent misalignment.

| Option | Description | Selected |
|--------|-------------|----------|
| Split: pin defect + assert via DataTable | Pin the misalignment in `KnownDefects`; get correct-by-value `'T'` coverage from the DataTable path. Record the deviation. | |
| Amend the roadmap criterion | Edit ROADMAP.md so the criterion matches reality. | |
| Pull the 'T' fix into Phase 1 | Add the missing `'T'` case (and the unmapped-column fix) in Phase 1 so the criterion is met literally. | ✓ |

**User's choice:** Pull the 'T' fix into Phase 1 — **against Claude's recommendation** (Claude had
recommended the split, to hold the Phase 1/Phase 2 boundary).
**Notes:** This choice partly cancelled the first decision, which triggered the reconciling question
below.

---

## Follow-up: Sample.ASD

| Option | Description | Selected |
|--------|-------------|----------|
| Investigate and type it correctly | Read `sample.dbf`'s descriptor for `ASD`, determine its real DBF type, give the property the correct CLR type. | ✓ |
| Leave it as `object` | Out of scope; synthetic fixtures supersede `sample.cs`. | |
| Delete the ASD property | Drop it entirely (risks triggering the unmapped-column defect). | |

**User's choice:** Investigate and type it correctly (the recommendation)
**Notes:** An `object` property matches no switch branch, so `ASD` is currently silently never
populated — exactly the class of bug this phase exists to surface.

---

## Follow-up: Fix scope (reconciling question)

Raised because fixing BOTH defects in Phase 1 would empty the `KnownDefects` category that decision 1
had just created — the two decisions were in tension. Claude also flagged that the Defect B fix is a
**live, consumer-visible behavior change** for Crossbow (which is silently reading misaligned garbage
today wherever an Aloha table has a column its model class doesn't declare).

| Option | Description | Selected |
|--------|-------------|----------|
| Fix both, drop KnownDefects | Fix both defects; no `KnownDefects` category needed. | |
| Fix 'T' only, pin the cursor bug | Minimum to make criterion #1 achievable; Defect B stays pinned for Phase 2. | |
| Fix both, keep KnownDefects for other finds | Fix both, but keep the category as the standing home for any further defect the harness surfaces. | ✓ |

**User's choice:** Fix both, keep KnownDefects for other finds
**Notes:** Resolves the tension. The build order is preserved and non-negotiable: build harness → pin
current behavior (green) → apply both fixes → re-assert correct values. The sequencing rationale
("nothing can safely precede Phase 1") is honored — neither fix is made blind. The phase boundary
moves to absorb two Phase 2-shaped fixes, deliberately and with eyes open. The `KnownDefects`
category survives because nothing in this parser has ever been asserted by value, so the harness is
expected to surface more defects during implementation (the `DtDbfReader` duplicate-column crash at
`DtDbfReader.cs:57-58` is already a candidate).

---

## Claude's Discretion

- Exact fluent API surface of `DbfFileBuilder` (method names, chaining shape).
- Test class/file decomposition and method naming, beyond the `KnownDefects` category requirement.
- Which specific byte to flip in the mutation test, and which fixture it targets.
- The concrete heterogeneous values chosen for fixture data (subject to the non-sentinel rule).

## Deferred Ideas

- **Stream / `byte[]` overload on `DbfReader`** — would remove the temp-file dance entirely, but it's
  a public API change → Phase 2 (API-01..08).
- **`DbfFormatException` + bounds checks** — Phase 2 (API-03, API-04). Phase 1's corruption fixtures
  are the direct inputs.
- **`ArrayList` → `List<FieldDescriptor>`** — Phase 2 (API-01).
- **Migration-note entry for the Defect B consumer-visible behavior change** — Phase 7 (DOCS-02).
- **Encoding / codepage support** — v2 (ENC-01).
