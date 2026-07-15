# Requirements: DbfTools

**Defined:** 2026-07-13
**Core Value:** Crossbow can build from a clean checkout on a fresh machine with no manual DLL steps.

**Milestone scope:** Hardening + packaging. No new DBF parsing features.
**Milestone boundary:** This roadmap ends when v1.0.0 is published to GitHub Packages and
proven restorable AND runnable from a .NET Framework 4.8 consumer. The Crossbow cutover
itself happens in the Crossbow repo and is a separate effort.

---

## v1 Requirements

### Testing (TEST)

The parser is byte-level and currently has zero meaningful coverage. These come FIRST —
they are the regression oracle that makes every later change safe.

- [x] **TEST-01**: A `DbfFileBuilder` test helper constructs valid DBF files byte-by-byte in memory, with caller-specified header, field descriptors, and records
- [x] **TEST-02**: Tests assert actual per-field VALUES (not just non-null / count > 0) for every DBF field type the parser supports: N, C, D, F, L, T
- [x] **TEST-03**: Fixtures use heterogeneous, non-sentinel data across multiple records, so a wrong byte offset or record stride actually fails a test
- [x] **TEST-04**: Deleted records (leading `*` / 0x2A) are covered and proven to be skipped
- [x] **TEST-05**: The `ReadDbf()` → `DataTable` path is covered, including inferred column types
- [x] **TEST-06**: `DbfFieldReader` min/max statistics are covered with known expected values
- [x] **TEST-07**: Edge cases are covered: empty table (zero records), boundary numeric values, empty/padded string fields, invalid date values
- [x] **TEST-08**: The hardcoded `d:\sample.dbf` path is removed; the committed `DbfToolsTests/sample.dbf` fixture is resolved relative to the test assembly
- [x] **TEST-09**: MSTest is upgraded from 2.2.10 to the current 4.x line, with coverlet updated to match
- [x] **TEST-10**: Optional integration tests run against real local Aloha DBF tables via a configurable path, and are excluded in CI by CATEGORY FILTER (not `Assert.Inconclusive`, which currently fails builds rather than skipping)
- [x] **TEST-11**: No real POS data is ever committed to the repository

### API Hardening (API)

Breaking changes are permitted — this ships as v1.0.0.

- [x] **API-01**: `DbfFieldReader.ReadDbf()` returns `List<FieldDescriptor>` instead of untyped `ArrayList`
- [x] **API-02**: `ReadDbf<T>()` no longer swallows exceptions — errors propagate to the caller instead of silently returning an empty list
- [x] **API-03**: A dedicated exception type (e.g. `DbfFormatException`) is thrown for malformed/unreadable DBF input, so callers can distinguish a parse failure from an empty table
- [x] **API-04**: All binary reads are bounds-checked — a bad offset or truncated file throws rather than reading adjacent memory or returning garbage
- [x] **API-05**: `CommandLineParser` PackageReference and `Options.cs` are removed from the library (CLI parsing does not belong in a library and must not ship in the package)
- [x] **API-06**: `<Nullable>enable</Nullable>` compiles, with `LangVersion` raised accordingly (netstandard2.0 defaults to C# 7.3, which rejects it)
- [x] **API-07**: Public API surface is audited — anything not intended for consumers is made `internal` (this is the one free window for that; after v1.0.0 it's a breaking change)
- [x] **API-08**: Public types and members carry XML doc comments, and the package ships the generated XML docs

### net48 Compatibility (COMPAT)

The crux of the milestone. Compiling to netstandard2.0 is NOT proof it loads under net48.

- [x] **COMPAT-01**: The library targets `netstandard2.0` and builds clean
- [x] **COMPAT-02**: A .NET Framework 4.8 test project references the library and EXECUTES real parse operations against it — proving runtime load, not just compilation
- [x] **COMPAT-03**: The net48 smoke test runs in CI as a required, blocking gate
- [x] **COMPAT-04**: A pack-time smoke test consumes the actual built `.nupkg` from a throwaway local feed and runs against it — catching packaging defects that a `ProjectReference` test structurally cannot see
- [x] **COMPAT-05**: `System.Data.DataTable` usage in `DtDbfReader` is confirmed working under netstandard2.0 (research says yes; this verifies it)

### Consolidation (CONS)

- [x] **CONS-01**: `DbfToolsNet` is deleted — but ONLY after COMPAT-02/COMPAT-03 are green. It is the fallback and must not be removed on the strength of a successful build alone.
- [x] **CONS-02**: Both .NET Reactor projects (`DbfTools.nrproj`, `DbfToolsNet/DbfToolsNet.nrproj`) are deleted; no obfuscation remains anywhere in the build
- [x] **CONS-03**: `DbfToolsNet` is cleanly removed from the solution (`dotnet sln remove`), and a clean clone builds with no dangling references
- [x] **CONS-04**: One library, one namespace (`DbfTools`), one package id (`DbfTools`) — a single source of truth for the parser

### Repository Structure (REPO)

- [x] **REPO-01**: `Directory.Build.props` centralizes shared MSBuild properties across projects
- [x] **REPO-02**: `Directory.Packages.props` (Central Package Management) eliminates the version drift currently present across projects
- [x] **REPO-03**: Console apps reference the library via `ProjectReference` in-repo (never `PackageReference` internally)
- [x] **REPO-04**: Exactly ONE project is packable; CI packs it by explicit path, never the solution

### Packaging (PKG)

- [x] **PKG-01**: The library produces a NuGet package with complete metadata: PackageId, Description, Authors, RepositoryUrl
- [x] **PKG-02**: The package is MIT licensed (`PackageLicenseExpression`)
- [x] **PKG-03**: The package includes a README
- [x] **PKG-04**: Builds are deterministic, with `ContinuousIntegrationBuild` set in CI
- [x] **PKG-05**: SourceLink is enabled and debug symbols are shipped (embedded PDB preferred, given GitHub Packages' symbol-server support is unconfirmed)
- [x] **PKG-06**: The package version is injected from the git tag — not hand-edited in the csproj

### CI/CD (CI)

- [x] **CI-01**: A build+test workflow runs on push and PR
- [x] **CI-02**: The workflow builds and tests the library on `ubuntu-latest`
- [x] **CI-03**: The net48 smoke test runs on `windows-latest` as a required gate
- [x] **CI-04**: A release workflow triggers on a version tag: build → test → pack → publish to GitHub Packages
- [x] **CI-05**: `nuget push` is gated on tests passing — a red test suite cannot publish
- [x] **CI-06**: The release workflow grants `permissions: packages: write` and authenticates with `GITHUB_TOKEN` for same-repo publish
- [x] **CI-07**: A prerelease tag is used for a full dry run BEFORE the real v1.0.0 tag — GitHub Packages versions are IMMUTABLE and a botched v1.0.0 can never be re-pushed under that number

### Consumer Auth (AUTH)

- [x] **AUTH-01**: A classic PAT with `read:packages` scope is created and verified against the private feed
- [x] **AUTH-02**: The consumer-side `nuget.config` pattern is documented and proven by an actual restore from a clean machine/runner
- [x] **AUTH-03**: Documentation explicitly states that `GITHUB_TOKEN` CANNOT restore cross-repo, and that encrypted `nuget.config` credentials are machine-bound and will not work in CI

### Console Tools (TOOLS)

- [x] **TOOLS-01**: `DbfToCsv` and `Dbf2ClassGenerator` build against the consolidated library on consistent, current target frameworks
- [x] **TOOLS-02**: `PublishTrimmed` is disabled for `DbfToCsv` (in `FolderProfile.pubxml`). Trimming is fundamentally incompatible with the parser's reflection-by-name property mapping. It is dormant today only because `DbfToCsv` uses the non-generic `DataTable` path — one refactor away from silent, exception-free data loss.
- [x] **TOOLS-03**: Both tools are verified to still work end-to-end after consolidation

### Release (REL)

- [x] **REL-01**: v1.0.0 is published to GitHub Packages
- [x] **REL-02**: The published package is restored and executed from a net48 consumer on a clean environment — the milestone's definition of done *(CI AUTH-02 net48 restore+execute of the byte-identical rc1 build + pack-smoke; manual fresh-machine half waived as a human-accepted CI-only override — see GO-NO-GO.md item 3)*

### Documentation (DOCS)

- [x] **DOCS-01**: README documents what the library is, how to install it from GitHub Packages (including the auth setup), and basic usage
- [x] **DOCS-02**: Breaking changes from the previous (unversioned) library are documented, so the Crossbow cutover has a migration note to follow

---

## v2 Requirements

Deferred. Tracked but not in this roadmap.

### Multi-Targeting

- **MT-01**: Add a `net8.0` TFM alongside `netstandard2.0` for modern consumers (better perf, Span, nullable). Only if perf demands it.

### Encoding

- **ENC-01**: Honor the DBF language-driver/codepage byte instead of assuming ASCII for all string fields. Real risk for POS data with accented characters or currency symbols — but not blocking Crossbow today.

### Packaging

- **PKG-V2-01**: Verify whether GitHub Packages serves a working symbol server for `.snupkg` (currently unconfirmed; embedded PDBs used as the safe default).

---

## Out of Scope

| Feature | Reason |
|---------|--------|
| New DBF parsing features | This milestone is hardening only |
| Fuzz testing | Threat model is trusted input from POS systems the author controls — not attacker-supplied |
| Resource-limit guards / elaborate format validation | Same threat model. Bounds-checking is the agreed depth. Deliberately narrows the original "hostile input" framing. |
| Committing real Aloha POS data to git | Permanent PII/payment-data exposure. Real tables stay local; synthetic fixtures are the CI oracle. |
| .NET Reactor obfuscation | Root cause of the unreproducible build; buys nothing for a self-consumed private package; endangers reflection-by-name mapping |
| `[Obsolete]` deprecation shims | No external consumers to protect. Breaking changes are free at v1.0.0. |
| Public API approval testing (PublicApiGenerator/Verify) | Ceremony at this scale — one private consumer |
| CodeQL / advanced security scanning | GitHub Advanced Security is a paid feature on private repos |
| Automated changelog/versioning tooling (MinVer, Nerdbank) | Hand-cut tags are explicit and sufficient at this cadence |
| Coverage-percentage CI gates | Encourages gaming the number; the real bar is "every field type asserted by value" |
| Migrating MSTest → xUnit | This is a hardening milestone, not a test-framework rewrite. Upgrade MSTest in place. |
| Making the package public | Stays private |
| **Crossbow cutover** | Lives in a different repo. This roadmap ends at a published, proven-restorable package. Tracked as a separate effort. |

---

## Traceability

Populated during roadmap creation (2026-07-13). Phase names are in `.planning/ROADMAP.md`.

| Requirement | Phase | Status |
|-------------|-------|--------|
| TEST-01 | Phase 1 | Complete |
| TEST-02 | Phase 1 | Complete |
| TEST-03 | Phase 1 | Complete |
| TEST-04 | Phase 1 | Complete |
| TEST-05 | Phase 1 | Complete |
| TEST-06 | Phase 1 | Complete |
| TEST-07 | Phase 1 | Complete |
| TEST-08 | Phase 1 | Complete |
| TEST-09 | Phase 1 | Complete |
| TEST-10 | Phase 1 | Complete |
| TEST-11 | Phase 1 | Complete |
| API-01 | Phase 2 | Complete |
| API-02 | Phase 2 | Complete |
| API-03 | Phase 2 | Complete |
| API-04 | Phase 2 | Complete |
| API-05 | Phase 2 | Complete |
| API-06 | Phase 2 | Complete |
| API-07 | Phase 2 | Complete |
| API-08 | Phase 2 | Complete |
| COMPAT-01 | Phase 3 | Complete |
| COMPAT-02 | Phase 3 | Complete |
| COMPAT-03 | Phase 3 | Complete |
| COMPAT-05 | Phase 3 | Complete |
| CI-01 | Phase 3 | Complete |
| CI-02 | Phase 3 | Complete |
| CI-03 | Phase 3 | Complete |
| CONS-01 | Phase 4 | Complete |
| CONS-02 | Phase 4 | Complete |
| CONS-03 | Phase 4 | Complete |
| CONS-04 | Phase 4 | Complete |
| REPO-01 | Phase 5 | Complete |
| REPO-02 | Phase 5 | Complete |
| REPO-03 | Phase 5 | Complete |
| REPO-04 | Phase 5 | Complete |
| TOOLS-01 | Phase 5 | Complete |
| TOOLS-02 | Phase 5 | Complete |
| TOOLS-03 | Phase 5 | Complete |
| PKG-01 | Phase 6 | Complete |
| PKG-02 | Phase 6 | Complete |
| PKG-03 | Phase 6 | Complete |
| PKG-04 | Phase 6 | Complete |
| PKG-05 | Phase 6 | Complete |
| PKG-06 | Phase 6 | Complete |
| COMPAT-04 | Phase 6 | Complete |
| AUTH-01 | Phase 6 | Complete |
| AUTH-02 | Phase 6 | Complete |
| AUTH-03 | Phase 6 | Complete |
| CI-04 | Phase 6 | Complete |
| CI-05 | Phase 6 | Complete |
| CI-06 | Phase 6 | Complete |
| CI-07 | Phase 7 | Complete |
| REL-01 | Phase 7 | Complete |
| REL-02 | Phase 7 | Complete (manual half waived — accepted override) |
| DOCS-01 | Phase 7 | Complete |
| DOCS-02 | Phase 7 | Complete |

**Coverage:**

- v1 requirements: **55 total** (recount during roadmap creation; the "47" figure in the
  initial draft was an undercount — the enumerated REQ-IDs sum to 55: TEST 11, API 8,
  COMPAT 5, CONS 4, REPO 4, PKG 6, CI 7, AUTH 3, TOOLS 3, REL 2, DOCS 2)

- Mapped to phases: **55**
- Unmapped: **0**

**Note on COMPAT-03 and CI-01/02/03 landing in Phase 3:** CONS-01 gates the deletion of
`DbfToolsNet` on COMPAT-02 *and* COMPAT-03 (net48 smoke test green **in CI**). The build+test CI
workflow therefore lands in Phase 3, not in a later CI phase — otherwise the gate on Phase 4
could not be satisfied. Phase 6 adds the release workflow (CI-04..06) on top of it.

---
*Requirements defined: 2026-07-13*
*Last updated: 2026-07-13 — traceability populated by roadmapper (7 phases, 55/55 mapped)*
