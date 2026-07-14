---
phase: 05-repo-restructure-console-tool-modernization
fixed_at: 2026-07-14T00:00:00Z
review_path: .planning/phases/05-repo-restructure-console-tool-modernization/05-REVIEW.md
iteration: 1
findings_in_scope: 11
fixed: 11
skipped: 0
status: all_fixed
---

# Phase 5: Code Review Fix Report

**Fixed at:** 2026-07-14
**Source review:** `05-REVIEW.md`
**Iteration:** 1
**Scope:** Critical + Warning (Info findings excluded, except IN-05 which was folded into CR-02)

**Summary:**
- Findings in scope: 11 (2 Critical, 9 Warning)
- Fixed: 11
- Skipped: 0

## Verification (final, on the committed tree)

| Check | Result |
|---|---|
| `dotnet build DbfTools.sln -c Release` | **0 errors** (21 warnings — unchanged from baseline) |
| `dotnet test DbfTools.sln -c Release --no-build` (net48) | **71 / 71 passed** (baseline 71) |
| `dotnet test DbfTools.sln -c Release --no-build` (net10.0) | **77 / 77 passed** (baseline 77) |
| `dotnet pack` into temp dir | **exactly 1 .nupkg** — `DbfTools.1.0.0.nupkg` |
| Trim/AOT ban, both Exe projects x both properties | **4/4 fail-closed**: exit 1, TOOLS-02 diagnostic, no artifact |
| Full `net48-smoke` job sequence, clean tree | **all 12 steps pass in order** |

No test floor was lowered. No CI guard was weakened.

## Fixed Issues

### CR-01: PublishTrimmed ban covered only DbfToCsv

**Files:** `Directory.Build.props`, `DbfToCsv/DbfToCsv.csproj`, `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj`
**Commit:** `f9d5b70`

Hoisted `BanPublishTrimmed` out of `DbfToCsv.csproj` into `Directory.Build.props` as a repo-wide
default-deny (mirroring the `IsPackable` doctrine), extended it to cover `PublishAot`, and widened
`UndefineProperties` to `"PublishTrimmed;PublishAot"` on both console `ProjectReference`s. Preserved
`BeforeTargets="Publish;PrepareForPublish"`.

**Discovery worth flagging:** the *pre-existing* `DbfToCsv` guard never actually emitted its TOOLS-02
diagnostic. A bare `dotnet publish -p:PublishTrimmed=true` dies inside the **implicit restore** with
NETSDK1124, because `UndefineProperties` is honoured by the build graph but **not** by NuGet's restore
graph walk. It was fail-closed only by accident of `DbfTools` being netstandard2.0 — an accident that
would evaporate the moment the library multi-targets. The CI proof therefore publishes with
`--no-restore` so it asserts on *our* target firing, not the SDK's. Documented in-file.

### CR-02: .gitignore PII deny-list was case-asymmetric

**File:** `.gitignore`
**Commit:** `33b3ad1`

Rewrote every DBF-family rule as a case-insensitive character class; added `*.mdx`/`*.ntx` (folds in
IN-05). Proven with `git -c core.ignorecase=false check-ignore`: **before**, `TABLE.FPT` (the memo
file, which holds real field content), `.CDX`, `.IDX` were **NOT ignored**; **after**, all are.
Both fixture negations still resolve — `sample.dbf` and `smoke.dbf` remain tracked.

### WR-01: anti-false-green floors contradicted their own comments

**File:** `.github/workflows/ci.yml`
**Commit:** `29c6937`

net48 floor 69 → **71**; net10.0 floor 75 → **77** (both equal to measured TRX counters). Proven
non-vacuous by running the real pwsh gate against a doctored TRX with one test removed: it failed with
"passed=70 is below the floor of 71 — net48 tests went missing". Under the old floor that TRX passed green.

### WR-02: REPO-02/REPO-03 regexes were vacuous

**File:** `.github/workflows/ci.yml`
**Commit:** `dee0192`

Both are *negative* guards — they pass when their pattern matches nothing, which is also what a typo'd
regex does. Added CONS-02-style sentinels that check each pattern **in both directions** (must match a
known violation; must NOT match a known-good line), using the *same* `$PATTERN` variable the real scan
uses. Proven by deliberately breaking it: typo'd REPO-02 → FAIL (vacuous); over-broad REPO-02 → FAIL
(over-broad); typo'd REPO-03 → FAIL; unmodified → PASS; a real inline `Version=` in a .csproj → CAUGHT.

### WR-03: REPO-03 positive control was brittle

**File:** `.github/workflows/ci.yml`
**Commit:** `a26e240`

Separator-agnostic path match (`[\\/]`) and a **floor** (`-lt 3`) instead of `-ne 3`. Widened the
negative pattern; verified it now catches two legal forms the old literal missed
(`Include='DbfTools'`, and reordered attributes).

### WR-04: trim ban never exercised in CI

**Files:** `.github/workflows/ci.yml`
**Commits:** `3d6caa4`, then `1711e89` (ordering fix)

Added a `net48-smoke` step asserting, for **both** Exe projects and **both** trim-implying properties:
non-zero exit, the TOOLS-02 diagnostic (positive control), **and no `.exe` produced**. Proven
non-vacuous by deleting the `BanPublishTrimmed` target: the step went RED on all 4 combinations, and
the publish then reached `Microsoft.NET.ILLink.targets` — i.e. the trimmer pipeline *was* entered,
confirming the ban is what stops it.

**Ordering bug I introduced and then caught:** publishing with `-p:PublishTrimmed=true` runs a build
that does **not** emit the apphost `.exe` into `bin/`. Measured: after the step runs, both console
`.exe` files are **gone**. Placed where I first put it (right after Build), it would have broken three
existing downstream steps (TOOLS-03 smoke, REPO-04 pack `--no-build`, net48 test `--no-build`) — trading
one missing guard for three broken ones. Moved to the end of the job and documented the constraint.
Caught only by running the full job sequence end-to-end rather than eyeballing the YAML.

### WR-05: Dbf2ClassGenerator had no PDB

**File:** `Dbf2ClassGenerator/Dbf2ClassGenerator.csproj`
**Commit:** `d4a4bcd`

`DebugType none` → `portable`, dropped redundant `DebugSymbols=false`. Verified `Dbf2ClassGenerator.pdb`
is now emitted (previously none was produced at all).

### WR-06: DbfTools packed with no metadata; version drift

**Files:** `DbfTools/DbfTools.csproj`, `.github/workflows/ci.yml`
**Commit:** `0eba888`

Declared `PackageId`, `Version`, `Authors`, `Description`, `PackageTags`, `RepositoryUrl`,
`RepositoryType`, `PackageReadmeFile`. **Deleted** the `AssemblyVersion`/`FileVersion` literals
(`1.0.0716.2252`, a date-stamped obfuscation-era leftover) so both derive from `<Version>` and cannot
drift again. Tightened the REPO-04 guard to read the *declared* `<Version>` from the csproj and require
`DbfTools.<Version>.nupkg` — no magic constant. Proven: version drift → FAIL; `<Version>` removed (the
original bug) → FAIL; real state → PASS.

Verified: AssemblyVersion/FileVersion now `1.0.0.0`, matching package `1.0.0`; README and XML docs are
inside the package.

**Deliberate omission:** `PackageLicenseExpression` was **not** set. The review suggested `MIT`, but this
repo has **no LICENSE file** — asserting a license the project does not carry would be worse than
omitting it. Flagged in-file; add both together when the license is decided.

### WR-07: byte-exact fixtures relied on git's binary heuristic

**File:** `.gitattributes`
**Commit:** `b31e498`

Declared `*.dbf`/`*.dbt` `binary` explicitly. Verified `git check-attr` reports `text: unset` /
`binary: set`, that no renormalization occurred (fixtures do not show as modified), and that both
`SmokeFixtureTests` still pass.

### WR-08: CLAUDE.md stale on facts this phase changed

**File:** `.claude/CLAUDE.md`
**Commit:** `afab67b`

Fixed the FodyWeavers.xml claim (the file was deleted) and the lockfile line (now CPM). Added a
**Build Infrastructure** section, and added **"Enabling trimming or AOT"** to **Anti-Patterns**, next to
"Reintroducing obfuscation" — it is the same silent-symbol-removal failure class. Every factual claim
re-verified against the tree before committing.

### WR-09: FolderProfile.pubxml duplicated the TFM and was never executed

**Files:** `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml`, `.github/workflows/ci.yml`
**Commit:** `b68fd77`

Removed the duplicated `<TargetFramework>` (inherited from the csproj), updated the profile's stale
pointer to `BanPublishTrimmed`, and added a CI step that actually publishes via the profile and asserts
`Publish\DbfToCsv.exe` lands. That step also proves the trim ban does **not** fire on a *legitimate*
publish — a guard that fails closed on valid input is not a working guard either.

## Skipped Issues

None.

## Notes for the human

1. **WR-06 license** is the one place I deliberately did not follow the review's suggestion. It asked for
   `PackageLicenseExpression=MIT`; there is no LICENSE file in the repo, so I left it unset rather than
   assert an unverified license. This needs a decision before the package ships publicly.
2. **CR-01's real finding** is broader than the review stated: the *existing* DbfToCsv guard was already
   not producing its own diagnostic. It was fail-closed only because `DbfTools` is netstandard2.0. If the
   library ever multi-targets a modern TFM, that accidental protection disappears — the hoisted target
   plus the CI proof are now what hold the line.
3. **Info findings** IN-01, IN-02, IN-03, IN-04, IN-06 were out of scope and remain open. IN-05 was folded
   into CR-02. IN-03 (exact CSV header assertion) is trivially satisfiable — the header is already exactly
   `CUST_NO,NAME,BALANCE,OPENED,ACTIVE`, confirmed during verification.

---

_Fixed: 2026-07-14_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 1_
