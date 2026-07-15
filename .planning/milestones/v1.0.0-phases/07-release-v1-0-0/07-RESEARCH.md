# Phase 7: Release v1.0.0 - Research

**Researched:** 2026-07-15
**Domain:** Git tag → GitHub Actions release-pipeline mechanics (MinVer tag rendering, GitHub Packages
prerelease/immutability semantics), and technical documentation authoring (README API tour,
standalone migration note) for an already-built, unmodified pipeline.
**Confidence:** HIGH

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

- **D-01: Standalone `MIGRATION.md` at repo root.** Not a README section, not a CHANGELOG. The
  roadmap requires the Crossbow cutover to be executable "from the document alone," so a focused,
  linkable standalone doc is the deliverable; the README stays about install + usage.
- **D-02: Include before/after code snippets** for the cutover (not just prose).
- **D-03: Breaking-change list is already enumerated in `.planning/STATE.md`** — namespace
  `DbfToolsNet` → `DbfTools`, `ArrayList` → `List<FieldDescriptor>`, exceptions now propagate
  (parse failures throw `DbfFormatException` instead of empty-collection/silent). STATE.md also
  flags two correctness corrections that MUST appear in the migration note: Defect A (`'T'`-field
  case) and Defect B (unmapped-column cursor desync).
- **D-04: Full API tour** (user chose this over the tighter default). Cover: (1) intro paragraph,
  (2) `DbfReader.ReadDbf<T>(path)`, (3) `DbfReader.ReadDataTable(...)`, (4) `DbfFieldReader`, (5)
  the error contract (`DbfFormatException`/`DbfFormatReason`/`Offset`; empty file → empty list, not
  an error).
- **D-05: Document the known `C`-field trim divergence.** `ReadDbf<T>()` trims; `ReadDataTable()`
  does not. Pinned by design (Phase 2, `EdgeCaseTests.PaddedStringFields_*`) — not a bug, but must
  be called out.
- **D-06: CI automated proof + one manual README walkthrough** for REL-02. CI (net48-smoke's
  AUTH-02) proves the package; a manual fresh-machine README-followed pass proves the docs.
- **D-07: `v1.0.0-rc1` first, gated by a written go/no-go checklist**, then the irreversible
  `v1.0.0` tag. Iterate `rc2`, `rc3`… only if a prior rc fails.
- **D-08: The go/no-go checklist must assert (at minimum):** rc pipeline green end-to-end; rc
  package listed on the feed; net48 clean-environment restore + execute succeeded (CI + manual);
  README usage complete; `MIGRATION.md` complete. Only when all are TRUE is the bare tag cut.
- **D-09: Clean up throwaway prereleases after `v1.0.0` is confirmed** — delete `0.0.1-packtest`
  and the `v1.0.0-rc*` prereleases from the feed. Deletion is allowed even though versions are
  immutable (immutability = can't re-push/overwrite a version; deletion is a separate operation).

### Claude's Discretion

- Exact rc tag string (`v1.0.0-rc1` vs `-rc.1` etc.) and MinVer's rendering of it — **resolved
  below** (see Standard Stack / MinVer Tag Rendering).
- Precise README section ordering and prose — subject to D-04's required coverage.
- Whether the go/no-go checklist lives in the phase docs, a PR body, or an issue — the planner
  picks the home; the content (D-08) is locked. **Recommendation below.**

### Deferred Ideas (OUT OF SCOPE)

- **Crossbow cutover** — different repo, not this milestone. `MIGRATION.md` is the artifact that
  enables it; performing it is not Phase 7 work.
- **GitHub Release page** (`gh release create`) — judged scope creep in Phase 6 (D-14/D-17); the
  definition of done is a restorable, runnable package, not a Release page.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| CI-07 | A prerelease tag drives a full dry run BEFORE the real v1.0.0 tag | Tag→pipeline trace (below) confirms `v1.0.0-rc1` matches `release.yml`'s `v*` trigger identically to a release tag, runs the SAME `call-ci` → `publish` graph with no prerelease-conditional skip. `git tag` + `git push` mechanics and post-merge sequencing documented under Pitfall 1. |
| REL-01 | v1.0.0 is published to GitHub Packages | Push mechanics + verification query documented (§ Tag → Pipeline Trace, § Verifying "listed on the feed"). |
| REL-02 | Restored + executed from a net48 consumer on a clean environment | D-06's two-proof split fully mapped: the EXISTING `AUTH-02` step in `ci.yml` (lines ~1089-1197) already re-runs on every tag push via `release.yml`'s `call-ci`, and its floating `Version="*-*"` PackageReference means it will automatically resolve and prove whatever is newest on the feed (rc1, then 1.0.0) with ZERO code change needed. The manual walkthrough is a NEW artifact this phase must produce (§ Manual DoD Walkthrough Mechanics). |
| DOCS-01 | README: what it is, install+auth, basic usage | Verified real public API signatures (§ Public API Surface) — do not invent signatures; every one below is quoted from the live `.cs` files. |
| DOCS-02 | Migration note, breaking changes + Defect A/B | Verified real OLD (`DbfToolsNet`, pre-deletion) vs NEW code side-by-side from git history (§ Migration Note Source Material) — exact diffs, not paraphrase. |
</phase_requirements>

## Summary

This phase does not build anything — it **drives** an already-complete, already-tested release
pipeline (Phase 6) with real git tags, and writes the two remaining documentation artifacts. The
research below resolves five genuine unknowns that Phase 6's research did not need to answer:
(1) exactly what package version string a `v1.0.0-rc1` tag produces under this repo's live MinVer
configuration, (2) GitHub Packages' actual prerelease-listing and version-immutability behavior
(confirmed empirically by this repo's OWN Phase 6 `0.0.1-packtest` publish, plus GitHub's own
docs), (3) a literal trace of `release.yml`/`ci.yml` proving the rc tag exercises the identical
graph as the real tag with no skip-on-prerelease branch, (4) the exact, verified public API
signatures for the README's usage tour, and (5) concrete mechanics for the manual fresh-machine
DoD walkthrough and the go/no-go checklist artifact.

**Primary recommendation:** Tag `v1.0.0-rc1` **on master, after the Phase 7 docs branch has been
merged** (not on the phase branch tip before merge) — this repo's own Phase 6 history shows what
goes wrong when a release tag is left off master's ancestry line (see Pitfall 1). Trust the
existing `AUTH-02`/pack-smoke CI steps to auto-validate whatever version is newest on the feed —
no new CI code is needed for the "prove the rc install works" half of CI-07/REL-02; only the go/no-go
checklist and the manual walkthrough are net-new artifacts, alongside `README.md`'s usage section
and the new `MIGRATION.md`.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Tag-driven version derivation (MinVer) | Build tooling (already built, Phase 6) | CI (fetch-depth, MinVer-CLI cross-check) | Unchanged this phase — Phase 7 only supplies the tag STRING; the mechanism that turns it into a package version is entirely Phase 6 output. |
| Release pipeline execution (build→test→pack→pack-smoke→publish) | CI/CD (GitHub Actions, already built) | — | Phase 7 does not modify `release.yml`/`ci.yml`. It is a pure consumer: push a tag, observe the run. |
| Prerelease dry-run verification | Human process (go/no-go checklist) | CI (existing AUTH-02/pack-smoke auto-reruns) | The automated half already exists and needs no new code; the human-judgment half (did the manual walkthrough succeed, is the README actually complete) has no existing artifact and is this phase's real net-new deliverable. |
| Consumer-facing documentation (README usage tour, MIGRATION.md) | Documentation | — | Pure content authoring against a frozen, already-shipped API surface — no code changes permitted this phase (per CONTEXT.md "No library source change"). |
| Definition-of-done proof (net48 restore+execute on a clean environment) | CI (automated half, existing) + Human process (manual half, new) | — | D-06's deliberate two-proof split: CI proves the *package*, a human proves the *docs are followable*. Two different claims, both required by ROADMAP criterion 4. |

## MinVer Tag Rendering — RESOLVED

`[VERIFIED: MinVer README (github.com/adamralph/minver), cross-checked via WebSearch citing the
same source]` MinVer's rule: **if the tag at HEAD is itself a version tag, MinVer uses that tag's
version AS-IS** (verbatim SemVer parse of whatever is after the `v` prefix) — no reformatting, no
inference. The "height" / auto-increment logic (`1.0.1-alpha.0.42`) only applies to commits *after*
a tag, never to the tagged commit itself.

Given this repo's live configuration — `DbfTools.csproj`: `<MinVerTagPrefix>v</MinVerTagPrefix>`,
MinVer 7.0.0 `[VERIFIED: NuGet.org registry, verified live in Phase 6 research]`:

| Git tag pushed | MinVer-derived package `Version` | Nupkg filename produced |
|---|---|---|
| `v1.0.0-rc1` | `1.0.0-rc1` | `DbfTools.1.0.0-rc1.nupkg` |
| `v1.0.0-rc.1` | `1.0.0-rc.1` | `DbfTools.1.0.0-rc.1.nupkg` |
| `v1.0.0` | `1.0.0` | `DbfTools.1.0.0.nupkg` |

Both `rc1` and `rc.1` are valid SemVer 2.0 prerelease identifiers (`rc1` is a single alphanumeric
identifier; `rc.1` is two dot-separated identifiers, `rc` and `1`) — MinVer accepts either
literally, and both satisfy `ci.yml`'s reshaped REPO-04 filename-shape regex
`^DbfTools\.\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?\.nupkg$` (`.github/workflows/ci.yml:699`) without
modification. **Recommendation: use `v1.0.0-rc1` (no dot)** — it is the literal string already
used in `ROADMAP.md`'s own phase-7 success criterion 1 example text, and matches this repo's
established no-dot precedent (`0.0.1-packtest`, not `0.0.1.packtest`). Either form works
mechanically; this is a style pick, not a correctness one.

**Iterating (`rc2`, `rc3`, per D-07):** each is just another tag; MinVer again uses it verbatim
since it is the tag AT the newly-tagged commit. No special handling required.

## GitHub Packages Prerelease + Immutability Semantics — RESOLVED

### Immutability (re-push is blocked)

`[VERIFIED: NuGet/Home issue tracker + GitHub Packages docs, cross-checked via WebSearch]` Pushing
a version that already exists returns **HTTP 409 Conflict** — *"A package with id 'X' and version
'Y' already exists and cannot be modified."* This is standard NuGet-server-protocol behavior and
applies to GitHub Packages' NuGet endpoint. **This repo has already proven this specific fact
live**, not merely read about it: Phase 6's `0.0.1-packtest` publish had to be *retargeted* (the
tag moved to a different commit) rather than re-pushed, specifically because the first publish
attempt failed before anything reached the feed — confirmed via `gh api .../versions` returning
404 *before* retargeting was judged safe (`06-06-SUMMARY.md`). Had the first attempt actually
succeeded in pushing, retargeting would have been impossible; a second `nuget push` of the same
version would 409.

### Deletion IS possible (D-09's assumption confirmed)

`[CITED: docs.github.com/en/packages/learn-github-packages/deleting-and-restoring-a-package]`
Deleting an *individual version* of a package (distinct from deleting the whole package) is
supported via the GitHub UI ("View and manage all versions" → delete) or the GraphQL/REST API.
Permissions: admin on the repo (repo-scoped package) or ownership (user-scoped package) — this
private repo's package is repo-scoped, so the repo admin (the author) can delete it. **Deleted
versions can be restored within 30 days** if the same package namespace is still free. Deletion is
therefore a real, available cleanup mechanism for D-09's `0.0.1-packtest` + `v1.0.0-rc*` cleanup —
distinct from "immutability," which only blocks *re-publishing the same version number*, not
*removing* it. **The docs do not explicitly state whether a deleted version's number can later be
re-published** — treat this as untested; do not plan to reuse a deleted rc version number.

Public packages have download-count deletion limits (5,000 downloads); this repo's package is
**private**, so no such limit applies — the D-09 cleanup is unrestricted.

### Prerelease listing behavior — a real gotcha for the go/no-go checklist (D-08)

`[VERIFIED: learn.microsoft.com/en-us/nuget/api/search-query-service-resource, cross-checked via
WebSearch]` The NuGet v3 **SearchQueryService** endpoint — the same `query?q=DbfTools` endpoint
this repo's own AUTH-01 check already uses — **excludes prerelease versions by default**. A
prerelease version is only returned if the request includes `prerelease=true` as a query parameter.

**This means the existing AUTH-01 `curl -u ... query?q=DbfTools` check will NOT show
`v1.0.0-rc1` as present**, even after a fully successful publish. If the go/no-go checklist's "rc
package listed on the feed" item (D-08) is checked with the unmodified AUTH-01 query string, it
will read `totalHits: 0` / an empty `data` array and could be misread as "publish failed" when it
actually succeeded. **The checklist (or a one-off verification command) must use
`query?q=DbfTools&prerelease=true`** to see the rc version, or use the out-of-band
`gh api user/packages/nuget/DbfTools/versions` call this repo already used successfully in
`06-06-SUMMARY.md` Task 2 (which lists ALL versions, prerelease or not, independent of the search
index). Once `v1.0.0` (a stable, non-prerelease version) is published, the *default* (no
`prerelease=true`) query will show it correctly.

### GitHub Packages prerelease restore — already proven working, not theoretical

This repo does not need to newly verify "can a net48 consumer restore a prerelease version from
this feed" — **it already has, live, in Phase 6.** `0.0.1-packtest` is a prerelease (contains
`-packtest`), and `06-07`'s AUTH-02 CI step restored, built, and ran against it successfully on the
real feed. The `PackSmoke.csproj.template`'s `Version="*-*"` (a floating version specifier that
explicitly includes prereleases — a bare `*` would NOT match a prerelease per NuGet's floating-version
docs) is exactly what makes the SAME unmodified AUTH-02 step auto-resolve to `v1.0.0-rc1` once it
is pushed (rc1 > 0.0.1-packtest by SemVer precedence), and then to `v1.0.0` once that is pushed
(a release version always sorts higher than any prerelease of the same or lower core version).
**No new CI code is required for this half of REL-02/CI-07** — it is a side effect of a step Phase
6 already built and landed, floating-versioned on purpose for exactly this future reuse.

## Tag → Pipeline Trace

Read `.github/workflows/release.yml` and `.github/workflows/ci.yml` directly (not paraphrased):

1. **Trigger:** `on: push: tags: ['v*']` (`release.yml:3-5`). `v1.0.0-rc1` matches this glob
   identically to `v1.0.0` — `v*` is a plain glob, not a SemVer-aware matcher; it does not
   distinguish prerelease from release tags at all.
2. **`call-ci` job:** `uses: ./.github/workflows/ci.yml` with `secrets: DBFTOOLS_READ_PAT` forwarded
   explicitly (`release.yml:23-26`). This re-runs BOTH `test` (ubuntu, TRX floor 77) and
   `net48-smoke` (windows, TRX floor 71, REPO-04 guard, pack-smoke, AUTH-02) — the **same jobs, same
   floors, same guards** that gate every push to master. There is no conditional in `ci.yml` that
   branches on whether the version is a prerelease; every check (obfuscation guard, CPM guard,
   pack-smoke, AUTH-02 restore+execute, trim-ban) runs unconditionally for any tag push.
3. **`publish` job:** `needs: [call-ci]`, **no `if:` key** (`release.yml:34-35`, deliberately, per
   D-14's structural-gate doctrine — a missing `if:` means the default `if: success()` applies, so
   a red `call-ci` skips `publish` entirely). Packs `DbfTools/DbfTools.csproj` by explicit path,
   asserts exactly 1 nupkg / 0 snupkg / no `0.0.0` in the version (pre-push assertion,
   `release.yml:84-107`), then `dotnet nuget push` with `GITHUB_TOKEN` (same-repo push; no PAT
   needed for push, only for consumer-side restore). **None of this branches on prerelease vs.
   release** — `v1.0.0-rc1` and `v1.0.0` drive byte-identical job graphs; the only difference is the
   git tag string, which flows through to the MinVer-derived version and nothing else.
4. **Branch protection does not gate tags.** `rulesets/master.json` has `"target": "branch"` — the
   required-status-checks/PR-required ruleset applies only to the `master` **branch ref**, not to
   tag pushes. `git push origin v1.0.0-rc1` (or `v1.0.0`) is **not** blocked by any PR requirement;
   anyone with push access to the repo can push a `v*` tag directly and it will trigger the
   publish-capable workflow immediately. `[VERIFIED: rulesets/master.json, read directly]`

**Conclusion for planning:** CI-07's "prerelease tag drives the FULL pipeline identically" claim is
not a risk to mitigate — it is a structural guarantee already built into the reusable-workflow
design (`workflow_call`), proven correct by construction (a called workflow's status is the AND of
its jobs; there is no version-string branching anywhere in either YAML file). The plan does not need
a task to "verify the rc tag exercises the same checks" as a separate research question — it needs
a task to **push the tag and observe the run**, then read the go/no-go checklist off real evidence.

## Public API Surface (verified against live source, not invented)

`DbfTools/DbfReader.cs`, `DbfTools/DtDbfReader.cs`, `DbfTools/DbfFieldReader.cs`,
`DbfTools/DbfFormatException.cs` read directly, 2026-07-15.

### 1. `DbfReader.ReadDbf<T>(string dbfFile)` — generic mapping (what Crossbow calls)

```csharp
public static List<T> ReadDbf<T>(string dbfFile) where T : new()
```
- Maps DBF columns to `T`'s **public instance properties by name, case-insensitive**
  (`BindingFlags.IgnoreCase | Public | Instance`).
- An unmapped DBF column (no matching property) is silently skipped — its bytes are still read to
  keep the cursor aligned (this is the Defect B fix; see Migration Note section).
- A mapped property whose column has an **undecodable field type byte** throws
  `DbfFormatException(UnsupportedFieldType)`.
- Returns a `List<T>`, one entry per non-deleted record. **A structurally valid file with zero
  records returns an empty list — not an error, does not throw.**
- Throws (unwrapped) `FileNotFoundException` if the file does not exist — the parser never read a
  byte, so wrapping it would misrepresent what failed.
- Throws `DbfFormatException` for any structural defect (truncated header, missing field-descriptor
  terminator, truncated record, unsupported type on a mapped column, etc.) — `Reason` identifies
  which.
- **Trims `'C'` (string) fields** (`DbfReader.cs:159-160`, `.Trim()` on the decoded string) — see
  the trim-divergence note below.

### 2. `DbfReader.ReadDataTable(string dbfFile)` — ADO.NET `DataTable` path

```csharp
public static DataTable ReadDataTable(string dbfFile)
```
- Every DBF column becomes a `DataColumn` — **no mapped/unmapped distinction**; every field is
  materialized.
- Column CLR types are decided **solely from the field descriptor's own type byte + declared scale
  (`field.count`)** — never by sampling record data (`N` with `count>0` → `decimal`, `count==0` →
  `long`; `C` → `string`; `D`/`T` → `DateTime`; `L` → `bool`; `F` → `double`).
- `DataTable.TableName` is the file name without its extension.
- Zero-record valid file → table with correct columns, **zero rows**, no throw.
- Throws `DbfFormatException(DuplicateFieldName)` for a blank or duplicate column name (real DBF
  files in the wild do have these) — a raw `DataTable.Columns.Add` would otherwise throw an
  undocumented, unwrapped `ArgumentException`/`DuplicateNameException`.
- **Does NOT trim `'C'` fields** (`DtDbfReader.cs:179`, no `.Trim()` call) — space-padded to the
  declared field width, unlike `ReadDbf<T>()`.

### 3. `DbfFieldReader` — schema / min-max statistics path (internal-visible, not `public`)

```csharp
internal class DbfFieldReader
{
    public Dictionary<string, long> MaxValues { get; }
    public Dictionary<string, long> MinValues { get; }
    public List<FieldDescriptor> ReadDbf(string dbfFile)
}
```
> **⚠ Correction for the README/DOCS-01:** `DbfFieldReader` is declared `internal`, not `public`
> (`DbfTools/DbfFieldReader.cs:7`). **It is not part of the package's public API surface and cannot
> be called by an external consumer at all.** CONTEXT.md's D-04 lists it as one of the four things
> the README's usage tour must cover, but as written today it is unreachable from outside the
> assembly. The planner has two options: (a) document it honestly as an **internal implementation
> detail, not consumer-usable**, and adjust the README wording accordingly (recommended — do not
> silently promise a capability that will not compile for a consumer), or (b) flag this as a scope
> question for the phase (making it `public` is a source change, and CONTEXT.md says "No library
> source change" for this phase). **This is a genuine discrepancy between CONTEXT.md's D-04 and the
> live source** — surface it explicitly rather than writing usage docs for a type an external
> project cannot reference.
- Resets `MaxValues`/`MinValues` on every call (`.Clear()` at the top) — calling it twice on the
  same instance for two different files does not merge stats.
- Silently skips (reads-and-discards) any field type it doesn't decode (e.g. Memo `'M'`) — this is
  a **deliberate divergence** from `DbfReader`'s throwing default, because this reader has no notion
  of a "declared property" to check against; it must be able to walk every real Aloha table
  regardless of unsupported column types.

### 4. The error contract (`DbfFormatException` / `DbfFormatReason` / `Offset`)

```csharp
public sealed class DbfFormatException : Exception
{
    public DbfFormatReason Reason { get; }
    public long Offset { get; }
}
```
- Derives from `System.Exception`, **not** `IOException` — a caller's `catch (IOException)` will
  not accidentally swallow a format defect.
- `Reason` is one of: `FileTooShortForHeader`, `MissingFieldDescriptorTerminator`,
  `InvalidHeaderLength`, `InvalidRecordLength`, `TruncatedRecordData`, `UnsupportedFieldType`,
  `TruncatedFieldDescriptor`, `InvalidRecordCount`, `DuplicateFieldName`.
- `Offset` is a **real byte offset within the file**, not a stream-local position.
- **Missing file** → native `FileNotFoundException`, unwrapped (deliberately not
  `DbfFormatException` — the parser never touched a byte).
- **Valid file, zero records** → returns an empty result (`List<T>` or zero-row `DataTable`), **not
  an error, does not throw** — this must be stated explicitly in the README to avoid a consumer
  writing unnecessary defensive code around an empty table.

### The `C`-field trim divergence (D-05) — verified in source AND in tests

`[VERIFIED: DbfReader.cs:159-160 vs DtDbfReader.cs:179, and DbfToolsTests/EdgeCaseTests.cs:216-238]`

```csharp
// DbfReader.cs (ReadDbf<T>) — TRIMS:
string stringValue = Encoding.ASCII.GetString(recReader.ReadBytes(field.fieldLen)).Trim();

// DtDbfReader.cs (ReadDataTable) — does NOT trim:
row[fieldIndex] = Encoding.ASCII.GetString(recReader.ReadBytes(field.fieldLen));
```

Test proof, same fixture bytes, opposite assertions (`EdgeCaseTests.cs`):
- `PaddedStringFields_ReadDbfGeneric_TrimsBlankToEmptyAndShortToContent` (line 216) — a 6-space
  blank field reads back as `string.Empty` via `ReadDbf<T>()`.
- `PaddedStringFields_ReadDbfDataTable_KeepsSpacesUntrimmed` (line 228) — the SAME fixture, via
  `ReadDataTable()`, reads back as `"      "` (6 literal spaces) and `"AB      "` (untrimmed).

This is **pinned by design**, not a bug — state it plainly in the README's API tour so a consumer
choosing between the two paths knows to `.Trim()` themselves if they pick `ReadDataTable()` and
want trimmed strings.

## Migration Note Source Material (DOCS-02) — verified before/after, not paraphrased

`.planning/STATE.md`'s "Known Risks" + "Carry-Forward from Phase 1" sections are the authoritative
enumeration (already written); this research adds the **exact old code**, recovered from git
history at the pre-deletion commit (`git show ae6ec18~1:DbfToolsNet/DbfReader.cs`), to support
D-02's before/after snippet requirement with real diffs instead of prose summaries.

### Breaking change 1: namespace `DbfToolsNet` → `DbfTools`

```diff
- using DbfToolsNet;
+ using DbfTools;
```
Every type Crossbow references moves namespace. Mechanical, but must be stated as step 1 — nothing
else in the migration works until this compiles.

### Breaking change 2: `ArrayList` → `List<FieldDescriptor>`

Old `DbfFieldReader`/internal field-descriptor collections were `ArrayList` (untyped); the field
descriptors collection is now `List<FieldDescriptor>` (typed). Any Crossbow code that cast an
`ArrayList` element or used `ArrayList`-specific members needs updating to generic-collection
equivalents.

### Breaking change 3: exceptions now propagate — verified via the actual deleted catch block

```csharp
// OLD (DbfToolsNet/DbfReader.cs, pre-deletion, verified via git show ae6ec18~1):
try
{
    // ... entire parse ...
}
catch (Exception ex)
{
    Console.WriteLine($"Broken: {ex.Message}");   // swallowed. records so far (possibly empty
                                                    // or partial) is still returned.
}
finally
{
    if (br != null) br.Close();
}
return records;
```

```csharp
// NEW (DbfTools/DbfReader.cs): no catch at all. A structural defect throws DbfFormatException;
// a missing file throws FileNotFoundException; a genuinely empty file returns an empty List<T>
// (no exception) -- these are now three DISTINCT, documented outcomes instead of one silent
// "maybe empty, maybe partial, check the console" outcome.
```

**This is the single most consumer-visible change.** A Crossbow code path that never wrapped a
`ReadDbf<T>()` call in `try/catch` — because the old library never threw — will now crash on any
malformed input it used to silently swallow. The migration note must say this explicitly, not just
list "exceptions now propagate" as a bullet: **any caller that relied on "a bad file just gives me
an empty/partial list, quietly" must add a `try/catch (DbfFormatException)` (and, separately, a
`FileNotFoundException` check if it didn't already have one — the old code's `if (!File.Exists)
return records;` pre-check is also gone).**

### Correctness correction — Defect A (verified via `DbfToolsTests/KnownDefectsTests.cs`)

The old `DbfToolsNet` reader (confirmed via `git show`) has **no `case 'T':` in its field-type
switch at all** — a `'T'` (timestamp) column silently falls through every `case`, consuming **zero
bytes**, and every field declared after it in the record reads misaligned garbage. Fixed in the new
library (`DbfReader.cs:227-250`): `'T'` now reads exactly 8 bytes and converts via the shared
Julian-timestamp helper.

```csharp
// Concretely (KnownDefectsTests.cs DefectA fixture): TSTAMP ('T', 8 bytes) followed by CODE ('C', 4
// bytes) containing "WXYZ". OLD behavior: CODE reads TSTAMP's own raw bytes instead of "WXYZ".
// NEW behavior: CODE correctly reads "WXYZ"; TSTAMP itself now parses to the real DateTime.
```

**Migration guidance:** any Crossbow model with a `'T'`-typed Aloha column, and every column
declared AFTER it in the same table, was silently reading wrong values under the old library. Those
values will now be CORRECT — which will look like a data change to anyone comparing old vs. new
output, even though nothing in the source Aloha table changed.

### Correctness correction — Defect B (verified via `DbfToolsTests/KnownDefectsTests.cs`)

The old reader's unmapped-column branch was a bare `continue;` with **no byte read** — if
Crossbow's model class does not declare a property for some DBF column, the old code never advanced
the cursor past that column's bytes, so every subsequent (mapped) column in the record read shifted,
garbage data. Fixed in the new library (`DbfReader.cs:88-96`): the unmapped-column branch now reads
and discards exactly `field.fieldLen` bytes before continuing.

```csharp
// Concretely (KnownDefectsTests.cs DefectB fixture): ALPHA, ORPHAN (unmapped), OMEGA, each 'C'
// fields. OLD: OMEGA reads ORPHAN's bytes instead of its own. NEW: OMEGA correctly reads its own
// value. Desync magnitude is proven to track ORPHAN's exact fieldLen (a 3-byte vs 6-byte ORPHAN
// produces a proportional, not fixed, misread) -- ruling out an off-by-one coincidence.
```

**Migration guidance — this is the sharpest, most consumer-visible correctness fix:** *any* Aloha
column Crossbow's model class does not explicitly declare was silently corrupting every column that
comes after it in the record, for as long as Crossbow has been running against the old library. This
is not a hypothetical edge case — it is the default outcome for any model that maps a subset of a
real table's columns (which is the normal, expected usage pattern). State this with the same
directness `KnownDefectsTests.cs`'s own comment uses: *"Crossbow was silently reading MISALIGNED
GARBAGE in that case before this fix."*

## Manual DoD Walkthrough Mechanics (REL-02, D-06)

The **automated** half (CI's `AUTH-02`) already exists and re-runs automatically on every tag push
(see § GitHub Packages Prerelease semantics above) — no new CI work needed. The **manual** half is
net-new for this phase. To be a genuine proof (not a repeat of what CI already does), it must differ
from CI's proof in the ways ROADMAP criterion 4 actually cares about:

| CI's `AUTH-02` proof | The manual walkthrough must instead... |
|---|---|
| Materializes a `.csproj` from a tracked template — never touches prose | Follow the **README's actual written instructions**, verbatim, as a first-time reader would |
| Runs on `windows-latest` (a GitHub-hosted, ephemeral runner) | Run on a **real physical/local machine** the author controls, ideally one that has never built this repo (or with the global NuGet cache + any local `DbfTools` build output deliberately cleared) |
| Floating `Version="*-*"` — auto-resolves highest | Pin the **exact** version per ROADMAP criterion 3: `<PackageReference Include="DbfTools" Version="1.0.0" />` (or `1.0.0-rc1` for the dry run) |
| PAT sourced from a GitHub Actions repo secret | PAT sourced from a **real local environment variable**, set by a human following README §7's instructions, not injected by CI config |

**Concrete steps for the plan to turn into tasks:**
1. Clear (or use a machine/VM without) the local NuGet global-packages cache
   (`dotnet nuget locals global-packages --clear`, or point `NUGET_PACKAGES` at a fresh empty dir)
   and confirm no local `DbfTools.dll`/project reference exists anywhere reachable.
2. Create a throwaway net48 console project.
3. Follow `README.md` sections in order: create/verify the classic PAT, run the `curl -u` check,
   write `nuget.config` from the README's template, set the `DBFTOOLS_READ_PAT` env var.
4. Add `<PackageReference Include="DbfTools" Version="1.0.0-rc1" />` (dry run) or `Version="1.0.0"`
   (real cut), restore, build.
5. Write a minimal `Program.cs` that calls `DbfReader.ReadDbf<T>()` (or `ReadDataTable`) against a
   real (or the committed `smoke.dbf`) DBF file and prints field values — confirm they are correct,
   not merely that the program exits 0.
6. Record PASS/FAIL as one line item in the go/no-go checklist, with a note of which machine/
   environment it ran on (this is the human-judgment evidence CI structurally cannot produce).

## Go/No-Go Checklist — recommended home (Claude's Discretion, D-07/D-08)

CONTEXT.md leaves the checklist's location to the planner. Recommendation: a **committed markdown
file**, e.g. `.planning/phases/07-release-v1-0-0/GO-NO-GO.md`, checked in alongside the phase's
other planning artifacts — not a PR body (this repo's tag pushes are not gated by a PR at all; see
§ Tag → Pipeline Trace point 4 — there is no PR to attach a body to for the tag-cut action itself)
and not a GitHub issue (adds ceremony this single-maintainer, single-consumer project has
deliberately avoided elsewhere — e.g. no CodeQL, no `[Obsolete]` shims, no GitHub Release page).
A committed file is durable, diffable, and consistent with this repo's "every control must be
inspectable" doctrine already established in Phase 6 (`06-CONTEXT.md`'s `code_context`). Content:
literally the five D-08 bullet points as checkboxes, each with a line for the evidence (a CI run
URL, a `gh api` output, a note about which machine the manual walkthrough ran on).

## Common Pitfalls

### Pitfall 1: Tagging the phase branch instead of master — confirmed to already be a live problem in this repo

**What goes wrong:** If `v1.0.0-rc1` (or `v1.0.0`) is tagged on the Phase 7 feature branch BEFORE
it is merged to `master`, and the branch is later **squash-merged** (this repo's ruleset permits
squash/merge/rebase; squash creates a brand-new commit hash on master), the tag's commit becomes an
orphan relative to master's history.

**Why it happens, empirically (not hypothetically) — verified live in this repo right now:**
```
$ git merge-base --is-ancestor v0.0.1-packtest master   # exit 1 (false)
$ git merge-base --is-ancestor v0.0.1-alpha master      # exit 1 (false)
```
**Both of this repo's existing release-adjacent tags are, right now, NOT ancestors of `master`.**
`06-06-SUMMARY.md` explicitly documents this as an accepted, foreseen consequence for
`v0.0.1-packtest` (a throwaway tag, fine to leave dangling). It must NOT be repeated for the real
`v1.0.0` tag — that tag should be a genuine, permanent part of `master`'s history so that (a)
`git describe` against master's future commits finds it, and (b) future non-tagged commits on
master compute a sensible `1.0.1-alpha.0.<height-from-v1.0.0>` instead of an unrelated/confusing
height count.

**How to avoid:** merge the Phase 7 docs branch (README + `MIGRATION.md`) to `master` FIRST via the
normal PR flow, THEN push `v1.0.0-rc1` and (later) `v1.0.0` against `master`'s actual HEAD commit —
not against the phase branch tip.

**Warning signs:** `git merge-base --is-ancestor <tag> master` returns non-zero after the tag is
pushed and the branch is merged.

### Pitfall 2: Reading AUTH-01's default query string as evidence the rc publish failed

**What goes wrong:** `query?q=DbfTools` (no `prerelease=true`) returns `totalHits: 0` for an rc-only
feed state even though the publish succeeded — because the NuGet v3 search endpoint excludes
prereleases by default.

**How to avoid:** use `query?q=DbfTools&prerelease=true`, or the already-proven
`gh api user/packages/nuget/DbfTools/versions` call (used successfully in `06-06-SUMMARY.md`), for
the go/no-go checklist's "rc package listed on the feed" item.

### Pitfall 3: Assuming `DbfFieldReader` is README-documentable as public API

**What goes wrong:** CONTEXT.md's D-04 lists `DbfFieldReader` as one of four things the usage tour
must cover, but it is declared `internal` in the live source
(`DbfTools/DbfFieldReader.cs:7`) — an external consumer cannot reference it at all. Writing usage
docs implying otherwise would document a capability that will not compile.

**How to avoid:** surface this to the user/planner explicitly (done above) rather than silently
writing around it; document it honestly as an internal implementation detail if D-04's letter
cannot be satisfied without a source change this phase forbids.

### Pitfall 4: Re-pushing a botched version number

**What goes wrong:** A failed or wrong `v1.0.0` publish attempt cannot be corrected by pushing the
same tag/version again — NuGet servers (including GitHub Packages) return 409 Conflict on a
duplicate version.

**How to avoid:** this is exactly why D-07's rc-first sequencing exists. If `v1.0.0-rc1` reveals a
problem, fix it and cut `v1.0.0-rc2` — never attempt to reuse `rc1` or jump straight to a
possibly-wrong `v1.0.0`.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---|---|---|---|
| Verifying a tag's version renders correctly | A guess, or re-deriving MinVer's parsing rules from scratch | Push the tag and read `minver -t v` / the actual produced `.nupkg` filename in the CI run | The CI job already runs `minver-cli` as an independent oracle (`06-01`'s REPO-04 cross-check) — trust the SAME mechanism that already gates every push, don't build a second one. |
| Checking whether a package is "on the feed" | Scraping the GitHub Packages web UI | `curl -u ... query?q=DbfTools&prerelease=true` (search index) or `gh api user/packages/nuget/DbfTools/versions` (authoritative, always current) | Both are already-proven, scriptable, and reusable across rc/stable without code changes. |
| A "does the README work" test | A new automated doc-linter that tries to execute README code blocks | The manual walkthrough (§ above) | This repo has explicitly rejected ceremony disproportionate to a single-maintainer, single-consumer project (no CodeQL, no `[Obsolete]` shims) — a from-scratch doc-execution harness for a five-step README is exactly that class of over-engineering for a one-time proof. |

**Key insight:** almost everything this phase needs already exists from Phase 6. The temptation to
build something new (a doc linter, a version-check script, a release-notes generator) should be
resisted — the pipeline, the restore proof, and the version-cross-check oracle are all already
built and already gate every push. Phase 7's job is to drive them with real tags and write prose.

## Validation Architecture

### Test Framework

| Property | Value |
|---|---|
| Framework | MSTest 4.3.2 (existing, unchanged) — but this phase adds **no new unit tests**; it is a docs + release-process phase |
| Config file | `DbfToolsTests/DbfToolsTests.csproj` (existing) |
| Quick run command | N/A this phase — no library code changes |
| Full suite command | `dotnet build DbfTools.CI.slnf -c Release` (existing `test`/`net48-smoke` jobs) — re-runs automatically on every tag push via `release.yml`'s `call-ci` |

### Phase Requirements → Test Map

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|---|---|---|---|---|
| CI-07 | rc tag drives full pipeline | integration (existing CI) | `git push origin v1.0.0-rc1` → observe the Actions run | ✅ (pipeline is Phase 6 output; nothing to build) |
| REL-01 | v1.0.0 listed on feed | manual/CLI verification | `gh api user/packages/nuget/DbfTools/versions` or `curl ... query?q=DbfTools&prerelease=true` | ✅ (commands only, no new file) |
| REL-02 (CI half) | net48 restore+execute, clean environment | integration (existing CI, AUTH-02) | re-runs automatically via `call-ci` on tag push, no new command | ✅ already in `ci.yml` |
| REL-02 (manual half) | fresh-machine README walkthrough | manual, human-judgment | steps enumerated in § Manual DoD Walkthrough Mechanics | ❌ Wave 0 — new checklist artifact, no code |
| DOCS-01 | README usage tour complete | manual content review | n/a — prose review against D-04's 5-item checklist | ❌ Wave 0 — new content |
| DOCS-02 | MIGRATION.md complete | manual content review | n/a — prose review against D-01..D-03 + Defect A/B | ❌ Wave 0 — new file |

### Sampling Rate

- **Per task commit:** N/A (no library code touched this phase; README/MIGRATION.md are content,
  not compiled artifacts — a markdown lint or `git diff` self-review suffices per commit).
- **Per tag push:** the FULL existing CI suite (`test` + `net48-smoke`, both TRX floors, REPO-04,
  pack-smoke, AUTH-02) via `release.yml`'s `call-ci` — this is unavoidable and automatic; it is not
  something the plan needs to invoke separately.
- **Phase gate:** the go/no-go checklist (D-08) fully checked TRUE before the bare `v1.0.0` tag is
  pushed.

### Wave 0 Gaps

- [ ] `.planning/phases/07-release-v1-0-0/GO-NO-GO.md` (or planner's chosen home) — the D-08
  checklist artifact; does not exist yet.
- [ ] `MIGRATION.md` at repo root — does not exist yet (confirmed via glob).
- [ ] README `## Usage` (or equivalent) section — does not exist; current `README.md` is
  install+auth only (69 lines, verified by direct read).
- No test-framework gaps — the existing MSTest suite and CI jobs need no new infrastructure for this
  phase.

## Security Domain

> `security_enforcement` is enabled (ASVS level 1) per `.planning/config.json`. This phase makes no
> library source changes and introduces no new authentication/authorization surface — Phase 6
> already completed the PAT-auth hardening (AUTH-01..03). The applicable categories below are
> narrow and mostly "not applicable, unchanged."

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|---|---|---|
| V2 Authentication | No (unchanged) | PAT-based auth already documented/verified in Phase 6; this phase only adds usage prose referencing the same, already-correct pattern. |
| V3 Session Management | No | Not applicable — a NuGet restore credential, not a session. |
| V4 Access Control | No (unchanged) | Repo-scoped GitHub permissions (admin-only package deletion) — unchanged this phase. |
| V5 Input Validation | No (unchanged) | No parser code touched; `DbfFormatException`'s existing contract is documented, not modified. |
| V6 Cryptography | No | Not applicable — no cryptographic operations in this phase's scope. |

### Known Threat Patterns for this phase's actual surface (docs + tag-push mechanics)

| Pattern | STRIDE | Standard Mitigation |
|---|---|---|
| Accidental secret disclosure in `README.md`/`MIGRATION.md` (a real token pasted into a code example while drafting) | Information Disclosure | Continue the established pattern (already in `README.md` today): every credential example uses a placeholder (`<your-token>`, `%DBFTOOLS_READ_PAT%`), never a literal value. Review the final diff for anything that looks like a real PAT (`ghp_...`) before committing. |
| Unreviewed tag push triggers an immediate publish-capable workflow — `rulesets/master.json`'s branch protection does NOT cover tag refs | Tampering / Elevation of Privilege | No new control added — this is an accepted residual risk consistent with the project's stated threat model (single trusted author, private repo, no external contributors). Document this fact plainly rather than silently relying on an untrue assumption that tag pushes are PR-gated like branch pushes are. |
| Classic PAT is account-wide, cannot be repo-scoped (D-18, already disclosed in README) | Information Disclosure (blast radius) | Already documented in `README.md` §2 — Phase 7 must not contradict or soften this disclosure when adding usage content around it. |

## Sources

### Primary (HIGH confidence)
- `DbfTools/DbfReader.cs`, `DbfTools/DtDbfReader.cs`, `DbfTools/DbfFieldReader.cs`,
  `DbfTools/DbfFormatException.cs` — read directly, 2026-07-15, exact line numbers cited above.
- `.github/workflows/release.yml`, `.github/workflows/ci.yml` — read directly, exact line ranges
  cited above.
- `DbfTools/DbfTools.csproj`, `Directory.Packages.props` — MinVer configuration read directly.
- `rulesets/master.json` — read directly, confirms `"target": "branch"`.
- `git show ae6ec18~1:DbfToolsNet/DbfReader.cs` — the actual pre-deletion old-library source,
  read directly for the migration note's before/after code.
- `DbfToolsTests/KnownDefectsTests.cs`, `DbfToolsTests/EdgeCaseTests.cs` — exact test names/line
  numbers cited for Defect A/B and the C-field trim divergence.
- `git merge-base --is-ancestor` — run live against this repo's actual tags, confirming Pitfall 1.
- `.planning/phases/06-packaging-private-feed-auth/06-06-SUMMARY.md`,
  `06-CONTEXT.md` — Phase 6's own documented precedent and decisions, read directly.

### Secondary (MEDIUM confidence)
- MinVer README (`github.com/adamralph/minver`) — WebSearch, cross-checked against this repo's live
  configuration and MinVer 7.0.0 (already `[VERIFIED: NuGet.org registry]` in Phase 6 research).
- `docs.github.com/en/packages/learn-github-packages/deleting-and-restoring-a-package` — WebFetch'd
  directly for deletion/restoration rules.
- `learn.microsoft.com/en-us/nuget/api/search-query-service-resource` — WebSearch, confirms the
  `prerelease=true` default-exclusion behavior (Pitfall 2).
- NuGet/Home issue tracker — WebSearch, confirms the 409-Conflict re-push behavior.

### Tertiary (LOW confidence)
- None — every claim above traces to either this repo's own source/git history or an official
  documentation source.

## Metadata

**Confidence breakdown:**
- MinVer tag rendering: HIGH — verified against this repo's live `.csproj`/`Directory.Packages.props`
  configuration and MinVer's documented, unambiguous "use the tag verbatim" rule.
- GitHub Packages prerelease/immutability semantics: HIGH — partially verified empirically by this
  repo's own Phase 6 publish history, partially cited from official docs.
- Tag→pipeline trace: HIGH — read directly from the live, unmodified YAML; no external source
  needed.
- Public API surface: HIGH — every signature quoted from live source read in this session.
- Migration note material: HIGH — old code recovered from git history via `git show`, not
  reconstructed from memory or STATE.md's prose summary alone.

**Research date:** 2026-07-15
**Valid until:** This research is tied to the CURRENT, unmodified state of `release.yml`/`ci.yml`/
`DbfTools.csproj`. It remains valid as long as Phase 7 does not modify those files (which CONTEXT.md
confirms is out of scope). Re-verify only if MinVer is upgraded past 7.0.0 or GitHub changes its
Packages NuGet-registry behavior (unlikely on a 30-day horizon, but re-check before acting if this
research is consumed more than ~60 days after 2026-07-15).
