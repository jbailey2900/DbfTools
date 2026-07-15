---
phase: 06-packaging-private-feed-auth
reviewed: 2026-07-15T00:00:00Z
depth: standard
files_reviewed: 9
files_reviewed_list:
  - .github/workflows/ci.yml
  - .github/workflows/release.yml
  - DbfTools/DbfTools.csproj
  - Directory.Build.props
  - Directory.Packages.props
  - LICENSE
  - PackSmoke/PackSmoke.csproj.template
  - PackSmoke/Program.cs
  - README.md
findings:
  critical: 0
  warning: 3
  info: 2
  total: 5
status: issues_found
---

# Phase 6: Code Review Report

**Reviewed:** 2026-07-15T00:00:00Z
**Depth:** standard
**Files Reviewed:** 9
**Status:** issues_found

## Summary

This is a packaging / CI-hardening phase: two GitHub Actions workflows, the packable
library `.csproj`, the two repo-wide build-invariant files, a MIT `LICENSE`, and a
net48 pack-smoke consumer (template + `Program.cs`). The work is unusually rigorous —
bidirectional regex sentinels, negative controls, red-first guard landings, an
independent minver-cli version oracle, PEReader-based embedded-PDB verification, and a
real net48 `PackageReference` restore against both a throwaway and the real private
feed. I deliberately treated the documented doctrine (trim ban, obfuscation guard,
red-first sentinels, the AUTH-01 "fail red on PAT expiry" acceptance) as correct-by-design
and did not flag it.

No BLOCKER-class defects were found. Secret handling is clean throughout — the only
tokens in the tree are `%DBFTOOLS_READ_PAT%` env references and `${{ secrets.* }}`
expressions; nothing is echoed, traced, or written to a committed file, and no inline
`Version=` violates CPM. The findings below are guard-completeness gaps, an operational
availability issue with a required check, and documentation-clarity items. All fail
closed (loud), none corrupt data or break the core "Crossbow restores from a clean
checkout" path.

## Warnings

### WR-01: AUTH-01 required check hard-fails in every secretless PR context (Dependabot, forks)

**File:** `.github/workflows/ci.yml:60-68`
**Issue:** The `test` job is a required status check (matched literally by
`rulesets/master.json`) and runs on every `pull_request` to master. Its first step,
AUTH-01, does:
```bash
if [ -z "$DBFTOOLS_READ_PAT" ]; then
  echo "::error::DBFTOOLS_READ_PAT secret is empty or unset ..."
  exit 1
fi
```
GitHub does **not** expose repository secrets to `pull_request`-triggered runs from
forks, nor to **Dependabot**-created PRs (Dependabot runs get their own isolated,
secret-less context). Any such PR therefore fails AUTH-01 with "secret is empty",
turning a *required* check permanently red and making the PR unmergeable — including
the automated NuGet/Actions-pin bump PRs Dependabot would open against the seven
`PackageVersion` pins and the SHA-pinned actions in these very workflows. This is a
foreseeable failure mode distinct from the documented "PAT expiry" acceptance (D-19),
which reasoned only about the credential going stale, not about contexts where the
secret is *structurally* unavailable.
**Fix:** Gate the AUTH-01 step so it does not hard-fail when the secret cannot exist,
while still failing loud when it *should* be present. For example, skip on Dependabot /
fork head refs:
```yaml
- name: Verify the read PAT is actually valid (AUTH-01)
  if: >-
    github.actor != 'dependabot[bot]' &&
    (github.event_name != 'pull_request' || github.event.pull_request.head.repo.full_name == github.repository)
  ...
```
Or split AUTH-01 into a separate non-required job so a missing-secret context does not
gate merges. If the intent really is "no PR merges without a live PAT ever," document
that Dependabot/fork PRs are unsupported so the next maintainer is not surprised.

### WR-02: Positive-control greps bypass the file's own tri-state git-grep discipline

**File:** `.github/workflows/ci.yml:359-363, 381-386`
**Issue:** This same step goes to great lengths (lines 301-347) to capture `git grep`'s
exit code with `set +e`/`set -e` and branch on all three states (0 match / 1 no-match /
≥2 git error), precisely because GitHub's bash runs with `-eo pipefail` and a collapsed
exit handling yields false results. But the *positive controls* in the same step abandon
that discipline:
```bash
PV_COUNT="$(grep -c '<PackageVersion ' Directory.Packages.props)"   # line 359
...
PROJECT_REF_FILES="$(git grep -l -E "$PROJREF_PATTERN" -- '*.csproj' | wc -l)"  # line 381
```
`grep -c` exits 1 when the count is 0, and `git grep -l` exits 1 (no match) or ≥2 (git
error). Under `-eo pipefail`, either causes the command substitution / pipeline to abort
the **step** *before* reaching the intended diagnostic (`-lt 6` / `-lt 3`). The guard
still fails closed (loud red), so this is not a false-green hole — but the specific,
actionable error message the author wrote ("REPO-03's positive control failed", etc.) is
unreachable in exactly the zero-match case it was written to explain, replaced by a bare
"process exited 1". That is the diagnostic-during-incident quality the rest of this file
explicitly protects.
**Fix:** Apply the same `set +e` capture used elsewhere in the step, or make the
substitutions total, e.g.:
```bash
PV_COUNT="$(grep -c '<PackageVersion ' Directory.Packages.props || true)"
PROJECT_REF_FILES="$(git grep -l -E "$PROJREF_PATTERN" -- '*.csproj' | wc -l || true)"
```
so the explicit `-lt` checks below run and emit their intended messages.

### WR-03: REPO-02 inline-version guard matches only attribute form, not child-element `<Version>`

**File:** `.github/workflows/ci.yml:267,302`
**Issue:** `INLINE_VERSION_PATTERN='PackageReference[^/]*Version='` is line-oriented and
only catches the self-closing attribute form
`<PackageReference Include="X" Version="1.0" />`. The equally-legal multi-line
child-element form is invisible to it:
```xml
<PackageReference Include="X">
  <Version>1.0</Version>
</PackageReference>
```
This is exactly the shape a hand-edit or an IDE "add package" action can produce, and it
is the same class of CPM violation REPO-02 exists to prevent. NuGet's own NU1008 does
reject it at restore, so the invariant is still enforced by a second mechanism and this
is not a correctness hole — but the CI guard's stated job is to be the enforcing control,
and it silently passes a real violation form.
**Fix:** Add a second scan (line-anchored is insufficient; use a multiline/child-element
check), e.g. grep for `<Version>` inside a `<PackageReference>` block, or add a companion
pattern and sentinel pair for the child-element form matching the existing bidirectional
sentinel doctrine.

## Info

### IN-01: README nuget.config example is not well-formed XML if pasted verbatim

**File:** `README.md:59-62`
**Issue:** The documented `nuget.config` embeds angle-bracket placeholders inside XML
attribute values:
```xml
<add key="Username" value="<your-username>" />
```
Raw `<` / `>` are not permitted inside an XML attribute value, so a reader who runs
`dotnet restore` before substituting `<your-username>` gets a cryptic XML parse error
rather than an auth error — the opposite of this section's intent ("verify the token
before touching MSBuild"). Every reader is expected to substitute, but the bracket
convention here collides with XML syntax specifically.
**Fix:** Use bracket-free placeholders, e.g. `value="YOUR_GITHUB_USERNAME"`, and note it
must be replaced. (The `ClearTextPassword` line is already fine — `%DBFTOOLS_READ_PAT%`
is valid.) The correct absence of `<clear />` here — a consumer legitimately needs
nuget.org alongside the private feed, unlike the CI pack-smoke config — is right and
should be kept.

### IN-02: Release-pushed artifact is never itself run through the REPO-04 nuspec/PDB verification

**File:** `.github/workflows/release.yml:62-63,68-101`
**Issue:** `call-ci` runs the full REPO-04 guard (nuspec metadata, embedded PDB,
deterministic `/_/` paths, minver cross-check) on `windows-latest`, but the artifact
actually pushed to the immutable feed is produced by a *separate* `dotnet pack` in the
`publish` job on `ubuntu-latest` (line 63) and is validated only by the lighter pre-push
assertion (1 nupkg / 0 snupkg / no 0.0.0, lines 68-91). Because the pack is deterministic
and driven by the same `.csproj` + tag, the two artifacts should be equivalent, so this
is not a defect today — but the one artifact that is irreversibly published is the one
that skips the deep nuspec/PDB checks. Worth being aware of if the deep checks ever catch
something the pre-push assertion does not.
**Fix (optional):** Either have the `publish` job download/reuse the CI-verified artifact,
or run the same nuspec/PDB assertions against `artifacts/release/*.nupkg` before push, so
the deep verification and the pushed bytes are the same artifact.

---

_Reviewed: 2026-07-15T00:00:00Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
