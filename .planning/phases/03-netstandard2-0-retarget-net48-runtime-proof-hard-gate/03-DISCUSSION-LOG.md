# Phase 3: netstandard2.0 Retarget + net48 Runtime Proof (HARD GATE) - Discussion Log

> **Audit trail only.** Do not use as input to planning, research, or execution agents.
> Decisions are captured in CONTEXT.md — this log preserves the alternatives considered.

**Date:** 2026-07-14
**Phase:** 3-netstandard2.0 Retarget + net48 Runtime Proof (HARD GATE)
**Areas discussed:** net48 test project shape, CI topology on ubuntu, "blocking gate" semantics, DbfToolsNet's role in CI
**Mode:** advisor (4 parallel `gsd-advisor-researcher` agents, calibration tier: standard)

---

## net48 test project shape

| Option | Description | Selected |
|--------|-------------|----------|
| A. Multi-target `DbfToolsTests` → `net8.0;net48` | Assembly name unchanged, so the existing `InternalsVisibleTo("DbfToolsTests")` grant carries over — zero new public surface. All ~38 tests run under both CLRs from one source. | ✓ |
| B. Separate project, linked sources | New net48 project `<Compile Include>`ing DbfToolsTests' sources. Costs a new permanent friend grant; link glob pulls `obj/*.AssemblyInfo.cs` → duplicate attribute errors. | |
| C. Hand-written net48 smoke subset | Small separate project. Only avoids the friend grant by abandoning `DbfFileBuilder` — which means duplicating the Phase 1 byte oracle. | |
| D. net48 console app, nonzero exit | Not a test project. Was the escape hatch for "MSTest dropped net48" — which research disproved. | |

**User's choice:** A — Multi-target `DbfToolsTests`.

**Notes:** Research disproved the premise that made this a hard call. `MSTest.TestFramework` 4.3.2
ships `lib/net462` and `MSTest.TestAdapter` 4.3.2 ships `build/net462`; the repo is on the classic
VSTest path (`EnableMSTestRunner` defaults `false` outside the `MSTest.Sdk` project SDK, which this
repo does not use). So `dotnet test -f net48` launches a genuine desktop-CLR `testhost.exe` with no
runner migration. With that structural argument for splitting gone, A wins decisively on the axis
Phase 2 explicitly priced (D-12: "the friend list is part of the public surface"). B and C both bill
a new permanent friend grant; A bills zero.

Research also surfaced four mechanical blockers not visible in the original framing: `coverlet.collector`
10.0.1 ships no net462/netstandard2.0 assets and hard-fails net48 **restore**; `LangVersion` defaults
to 7.3 on Framework TFMs, breaking `GlobalUsings.cs`; `DbfFileBuilder.FieldSpec`'s `init` accessors
need an `IsExternalInit` shim on net48; and the `Dbf2ClassGenerator` ProjectReference needs both a
TFM condition **and** a `Compile Remove` of `GeneratorRoundTripTests.cs`.

---

## CI topology on ubuntu

| Option | Description | Selected |
|--------|-------------|----------|
| D + B. Split scopes, `.slnf` for ubuntu | ubuntu = library + tests scoped by a committed `DbfTools.CI.slnf` (portability canary); windows = full solution + net48 smoke test (the real gate). Satisfies CI-02 and CI-03 literally. | ✓ |
| D + A. Split scopes, explicit paths | Same split, but ubuntu builds by explicit `.csproj` path. One less file; scope lives in YAML strings. | |
| C. Windows-only, drop ubuntu | One toolchain, builds everything. Requires amending CI-02, bills 2×, loses the Linux portability signal. | |
| Commit NuGet lockfiles too | D+B plus `RestorePackagesWithLockFile=true`. Unblocks setup-dotnet caching; adds lockfile churn. | |

**User's choice:** D + B — split scopes, `.slnf` scoping the Linux job.

**Notes:** My original framing claimed `dotnet build` could not build the legacy `DbfToolsNet.csproj`
and that .NET 10 would need installing on runners. **Both were false.** Research verified: the legacy
csproj builds fine under `dotnet build` (it is BCL-only and hits no Framework-only MSBuild tasks), and
.NET 10 is GA and preinstalled on both runner images. Also corrected: `windows-latest` migrated to
Windows Server 2025 + VS **2026** about a month ago, and it carries the 4.8 targeting pack out of the
box — so `microsoft/setup-msbuild` is unnecessary.

Lockfiles were declined for this phase and deferred to Phase 5, where `Directory.Packages.props` and
central version pinning already live. Consequence: `setup-dotnet`'s `cache: true` **must not** be
enabled — it throws when no `packages.lock.json` exists.

---

## "Blocking gate" semantics

**⚠️ This area required a correction mid-discussion.** A researcher concluded from GitHub's plan-tier
docs that rulesets are unavailable on private repos on the Free plan, and **inferred** this repo was
Free without verifying. The user challenged it directly ("did you verify or assume?"). It had assumed.
`gh api user` returns `plan: null` because the CLI token's scopes (`gist, read:org, repo, workflow`)
omit `user` — so the claim was *unsupported*, not proven. **The user confirmed `jbailey2900` is a
GitHub Pro account**, which put rulesets back on the table and reopened the decision.

Verified by direct API call: repo is private, `/rulesets` returns `[]`, `/branches/master/protection`
returns 404 "Branch not protected". Nothing to migrate.

| Option | Description | Selected |
|--------|-------------|----------|
| Ruleset on master, PR required | Ruleset via `gh api` from a committed `rulesets/master.json` requiring the `net48-smoke` check + a PR to merge. Fully literal COMPAT-03/CI-03. | ✓ |
| Ruleset + admin bypass | Same, but the author can bypass. Gate real for PRs, decorative if bypass is habitual. | |
| Workflow-internal only (`needs:`) | No ruleset. Gate lives in the repo and survives a clean checkout, but nothing stops a red push to master. Requires rewording COMPAT-03/CI-03. | |
| Ruleset now + `needs:` too | Both layers. | |

**User's choice:** Ruleset on master, PR required. User explicitly asked for hands-on help configuring
the GitHub-side settings.

**Notes:** The argument *against* (recorded in CONTEXT.md D-08 so it is not re-fought): a ruleset's
enforcement state lives in GitHub's settings database, not the repo — it cannot be diffed, does not
survive a fork, and does not come along in a clean checkout, which is in tension with the milestone's
core value. The decision accepts that tension deliberately, because `needs:` alone cannot stop a red
push to master and Phase 4 deletes the only fallback. `needs: [test, net48-smoke]` is kept regardless,
since it is what makes Phase 6's CI-05 structural rather than policy.

### Follow-up: ruleset timing

| Option | Description | Selected |
|--------|-------------|----------|
| Apply now; phases 4–7 use PRs | Gate is live before Phase 4 — the phase that deletes the fallback. Requires `git.branching_strategy` to change from `"none"`. | ✓ |
| Apply at milestone end | No disruption during the milestone, but the gate protects nothing during the window it was designed for. | |
| Apply now, with admin bypass | Live but bypassable. | |

**User's choice:** Apply now; phases 4–7 move to a branch + PR flow.

**Notes:** Makes `.planning/config.json`'s `git.branching_strategy: "none"` **wrong and
milestone-breaking** — changing it is now a load-bearing deliverable of this phase, not cleanup.
Ordering trap noted: a status check name does not appear in GitHub's required-checks list until a job
with that name has reported once, so workflow → run → ruleset is a forced sequence.

---

## DbfToolsNet's role in CI

| Option | Description | Selected |
|--------|-------------|----------|
| D. Verify untouched, not building | Assert `git diff --exit-code` shows zero changes under `DbfToolsNet/`; record one local build in VERIFICATION.md. Untouched ⇒ still builds, so strictly stronger than a compile check. Requires amending criterion #5's wording. | ✓ |
| A. Build it in CI on the windows job | One line, genuinely cheap now that the legacy-csproj objection is disproven. Satisfies criterion #5 literally. Proves a tautology; deleted next phase. | |
| Both A and D | Belt and braces. | |
| B. Ignore it entirely | No evidence of any kind for a later auditor. | |

**User's choice:** D — verify untouched, not building.

**Notes:** The researcher was asked not to be a pushover on criterion #5's literal wording, and wasn't.
Three arguments carried it: (1) Phase 3 modifies zero bytes of `DbfToolsNet/`, so a CI compile is a
tautology whose result is known before the phase starts; (2) `git diff --exit-code` tests the
criterion's *actual intent* ("it has not been touched") and is strictly stronger, since untouched
implies still-builds; (3) most importantly, `DbfToolsNet`'s source is **stale by design** — it is the
pre-Phase-1 parser, still carrying Defects A and B and none of Phase 2's hardening. A green CI badge
would assert "the fallback is healthy" about a parser we have *proven* corrupts data.

The researcher also established that `DbfToolsNet` is not really a runnable fallback at all: if the
retarget fails, the author reverts and keeps shipping the Feb-2024 obfuscated DLL, which survives in
three byte-identical copies across sibling repos. The real escape hatch is git history plus deployed
binaries.

**→ Requires amending ROADMAP.md criterion #5.**

---

## Incident: deleted build output

The `DbfToolsNet` researcher ran `rm -rf DbfToolsNet/bin DbfToolsNet/obj` to force a clean rebuild
**without listing the directory first**, and self-disclosed it. Both paths are gitignored, so no
tracked file was lost and git state was unharmed — but `DbfToolsNet.nrproj` writes .NET Reactor's
output to `bin/Release/DbfToolsNet_Secure/`, so a copy of the Feb-2024 obfuscated DLL was plausibly
destroyed.

Assessed: the artifact survives in **three byte-identical copies** (md5 `7bc45e99994430fe0fdb45cd450e6941`,
100,352 bytes) at `POSabilitiesCytoplasm/DbfToolsNet.dll`,
`HouseReport/HouseReport/bin/Release/DbfToolsNet.dll`, and
`HarborDocks.Labor/HarborDocks.Labor/bin/Release/DbfToolsNet.dll`. Fully recoverable.

**User's decision:** leave it — gitignored, Phase 4 deletes the project anyway, and copies survive.
Declined the offer to inventory the copies in PROJECT.md (paths are recorded in CONTEXT.md D-09).

---

## Claude's Discretion

- Workflow file name and job names — **but the net48 job's name becomes the ruleset's required check
  name**; renaming it later silently un-enforces the gate.
- `init` → `set` vs. an `IsExternalInit` shim for `DbfFileBuilder.FieldSpec` (`set` preferred).
- Exact `.slnf` file name and project list.
- How "the net48 tests actually ran" is asserted (test-count threshold, TRX upload, logger check).
- Whether `System.Data.Common` needs an explicit reference for COMPAT-05 — **verify, don't assume**.
- Debug vs. Release configuration in CI.

## Deferred Ideas

- **Commit NuGet lockfiles** (`RestorePackagesWithLockFile=true`) — natural home is **Phase 5**,
  alongside `Directory.Packages.props` and central version pinning.
- **Multi-targeting the library `netstandard2.0;net8.0`** — Out of Scope per PROJECT.md.
- **Making the repo public** — rejected as a category error (a security decision requiring a git
  history audit for Aloha PII, not a CI decision). Moot now that Pro is confirmed.
- **Restoring `DbfToolsNet/bin/Release/DbfToolsNet_Secure/`** — declined.
- **Inventorying the Feb-2024 DLL's locations in PROJECT.md** — offered, declined.
