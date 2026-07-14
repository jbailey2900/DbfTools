# Branch rulesets

`master.json` is the committed definition of the ruleset protecting `master`. GitHub stores ruleset
state **server-side**, not in the repo — this file is the reproducible source of truth for what that
state is supposed to be, so it can be diffed, reviewed, and reapplied on a fork or migration.

## What it enforces

| Rule | Effect |
|---|---|
| `required_status_checks` → `net48-smoke` | **The Phase 3 hard gate.** A red net48 runtime proof blocks the merge. This is what authorizes Phase 4 to delete the `DbfToolsNet` fallback. |
| `required_status_checks` → `test` | The ubuntu library/portability job must also be green. |
| `strict_required_status_checks_policy` | The branch must be up to date with `master` before merging — so the checks ran against the code that will actually land. |
| `pull_request` (0 approvals) | Changes reach `master` via PR. Zero approvals required, so a solo author can self-merge — the gate is the *checks*, not a reviewer. |
| `deletion`, `non_fast_forward` | `master` cannot be deleted or force-pushed. |
| `bypass_actors: []` | **No bypass.** Direct pushes to `master` are refused, including for the repo admin. |
| `integration_id: 15368` on both checks | **The green must come from GitHub Actions.** Required checks otherwise match by *name alone*, so a commit status named `test` or `net48-smoke` — postable via the Statuses API by anything holding a write-scoped token — would satisfy the gate without any CI having run. Pinning the app id means only a genuine Actions check-run counts. `15368` is the `github-actions` app. |

## ⚠️ Ordering trap — apply is a THREE-step sequence

A status check name does not exist in GitHub's required-checks list until **a job with that name has
reported at least once**. Applying this ruleset before the workflow has run will fail or silently
require a check that can never go green (blocking every PR).

1. Land `.github/workflows/ci.yml` on `master` (before the ruleset is active — direct push still works).
2. Let it run **once** on `master`. Confirm both `test` and `net48-smoke` appear as checks.
3. **Then** apply this ruleset.

## Apply

```bash
gh api repos/jbailey2900/DbfTools/rulesets \
  --method POST \
  --input rulesets/master.json
```

## Verify

```bash
# List rulesets (should show one, id + name)
gh api repos/jbailey2900/DbfTools/rulesets --jq '.[] | {id, name, enforcement}'

# Full detail of the applied rules
gh api repos/jbailey2900/DbfTools/rulesets/RULESET_ID --jq '.rules'
```

## Update after editing this file

```bash
gh api repos/jbailey2900/DbfTools/rulesets/RULESET_ID \
  --method PUT \
  --input rulesets/master.json
```

## Escape hatch

`bypass_actors` is empty by design. To temporarily unblock a direct push (e.g. a broken CI config that
cannot be fixed through a PR because the PR itself cannot go green):

```bash
# Disable without deleting — preserves the definition
gh api repos/jbailey2900/DbfTools/rulesets/RULESET_ID \
  --method PUT -f enforcement=disabled

# ... push the fix, then re-enable
gh api repos/jbailey2900/DbfTools/rulesets/RULESET_ID \
  --method PUT -f enforcement=active
```

Prefer `enforcement: evaluate` (report-only, no blocking) over `disabled` if you want to keep seeing
what *would* have been blocked.

## Requires

GitHub **Pro** or above for rulesets on a private repository. Confirmed for `jbailey2900`.
