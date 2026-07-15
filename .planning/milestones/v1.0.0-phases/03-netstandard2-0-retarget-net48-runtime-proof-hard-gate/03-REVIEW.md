---
phase: 03-netstandard2-0-retarget-net48-runtime-proof-hard-gate
reviewed: 2026-07-14T16:20:00Z
depth: standard
files_reviewed: 7
files_reviewed_list:
  - .github/workflows/ci.yml
  - DbfTools.CI.slnf
  - DbfTools/DbfTools.csproj
  - DbfToolsTests/DbfToolsTests.csproj
  - DbfToolsTests/Fixtures/DbfFileBuilder.cs
  - rulesets/README.md
  - rulesets/master.json
findings:
  critical: 2
  warning: 5
  info: 5
  total: 12
status: issues_found
---

# Phase 3: Code Review Report

**Reviewed:** 2026-07-14T16:20:00Z
**Depth:** standard
**Files Reviewed:** 7
**Status:** issues_found

## Summary

The TFM work is sound. The retarget to `netstandard2.0` introduces no behavioral risk I can
find: nothing in `DbfTools` uses a BCL surface unavailable on netstandard2.0, the `Pack = 1`
struct layouts are untouched, and no trimming/obfuscation/ILLink property was introduced (the
removal of `PlatformTarget x64` and the `DebugType none` → `portable` flip both move *away* from
the symbol-renaming hazards that would silently break reflection-by-name mapping). Both downstream
consumers (`DbfToCsv` net10.0, `Dbf2ClassGenerator` net8.0) reference netstandard2.0 without
issue, `DbfToolsNet/` is untouched, and `DbfTools.CI.slnf` correctly excludes the VB/net48 project
so the ubuntu leg can build. CI is verifiably green (run 29346999485: 75 net8.0 / 69 net48
passing). Supply chain is in good shape: all three actions are SHA-pinned, `permissions:` is
`contents: read`, and the trigger is `pull_request` not `pull_request_target`.

The problems are concentrated in the *gate* — the thing this phase exists to build. Two of them
are fail-open paths against the project's own governing principle ("green is not proof"):

1. The `test` job is a required check with **no anti-false-green gate at all**, and
   `dotnet test` does **not** fail on zero discovered tests by default. That check can go green
   having executed nothing.
2. The ruleset requires two check *contexts* by name+app-id, but for `pull_request` events GitHub
   runs the workflow **from the PR head**. A PR that keeps the job names and guts the bodies
   produces two authentic Actions check-runs, both green, and with `required_approving_review_count: 0`
   the author self-merges. The gate is attested by the very commit it is supposed to be
   constraining.

Neither is exotic; both are the standard way this class of control is defeated, and both are
cheaply fixable. The remaining findings are hardening (the `40` floor is a magic number with 29
tests of slack; the TRX assertion ignores half the failure counters) plus a latent correctness
trap in `DbfFileBuilder` where declared field length and emitted byte count can silently diverge.

## Critical Issues

### CR-01: `dotnet test` does not fail on zero tests — the `test` required check can be vacuously green

**File:** `.github/workflows/ci.yml:32-33` (and, as defense-in-depth, `:54-55`);
`DbfToolsTests/DbfToolsTests.csproj:3-11`

**Issue:** The ruleset requires **both** `test` and `net48-smoke`. Only `net48-smoke` has an
anti-false-green gate. The `test` job's last step is:

```yaml
run: dotnet test DbfTools.CI.slnf -c Release --no-build -f net8.0 --filter "TestCategory!=Integration"
```

VSTest's default behavior is to **exit 0 when no tests are discovered** — that is precisely why
the `TreatNoTestsAsError` MSBuild property exists, and it defaults to `false`. Any change that
causes zero discovery on the net8.0 leg (a typo'd `--filter`, a `TestCategory` rename, an adapter
resolution failure, the slnf ceasing to resolve `DbfToolsTests`, an `IsTestProject`/TFM
mis-condition) produces a **green required check that ran nothing**. The phase's stated corollary
is "green is not proof," and one of the two required checks is exactly that.

This also silently weakens `net48-smoke`: the TRX gate at `:57-74` is the only thing catching
zero-discovery there, and it is a bolt-on rather than the build failing at source.

**Fix:** Make zero tests an error at the project level, so it holds for *both* legs and for local
runs, then keep the TRX gate as belt-and-braces:

```xml
<!-- DbfToolsTests/DbfToolsTests.csproj -->
<PropertyGroup>
  <TargetFrameworks>net8.0;net48</TargetFrameworks>
  ...
  <!-- vstest exits 0 when a filter matches nothing. A required check that discovered zero
       tests must be RED, not green. -->
  <TreatNoTestsAsError>true</TreatNoTestsAsError>
</PropertyGroup>
```

And mirror the counter assertion on the ubuntu leg so both required checks carry the same proof
obligation (emit `--logger "trx;LogFileName=net8.trx"` and run the same PowerShell/`xmllint`
counter check, ideally factored into `.github/actions/assert-trx/action.yml` so the two legs
cannot drift).

---

### CR-02: The hard gate is satisfiable by a PR that rewrites `ci.yml` — the ruleset pins provenance, not content

**File:** `rulesets/master.json:30-40`, `rulesets/master.json:18-28`; `rulesets/README.md:17`

**Issue:** `master.json` requires check contexts `net48-smoke` and `test`, pinned to
`integration_id: 15368`. `README.md:17` claims this means "only a genuine Actions check-run
counts." That closes the Statuses-API forgery path — correct and worth having — but it does not
close the one that matters here.

For `pull_request` events, GitHub executes the workflow **as it exists on the PR head ref**. So a
PR can, in the same commit range that changes the library:

- delete the `Assert net48 tests actually ran` step (`ci.yml:57-74`), and/or
- replace `dotnet test ...` with `run: echo ok`,

while leaving the job **names** `test` and `net48-smoke` intact. Both jobs then report as
authentic `github-actions` check-runs with the required context names, both green. Combined with
`required_approving_review_count: 0` (`master.json:23`) and
`require_last_push_approval: false` (`master.json:26`), the author self-merges. `bypass_actors: []`
is true but irrelevant — nothing was bypassed; the gate was *reprogrammed by the thing it was
gating*. The net48 runtime proof, which Phase 4 is supposed to rely on to delete the `DbfToolsNet`
fallback, is therefore self-attested.

**Fix:** Pick at least one of these, and correct the README's threat-model claim either way.

1. **Put the workflow surface behind review** (strongest available for this repo shape) — add a
   `CODEOWNERS` and turn on code-owner review for it, so `.github/**` and `rulesets/**` cannot be
   changed in a self-merged PR:

   ```
   # .github/CODEOWNERS
   /.github/workflows/  @jbailey2900
   /rulesets/           @jbailey2900
   ```
   ```json
   // rulesets/master.json  → pull_request parameters
   "require_code_owner_review": true,
   "require_last_push_approval": true
   ```
   Note the consequence, and state it in the README: since an author cannot approve their own PR,
   a solo maintainer changing `ci.yml` must now deliberately use the documented
   `enforcement=disabled` escape hatch. That friction is the point — it converts a silent gate
   weakening into an explicit, logged admin action.

2. Or hoist the proof out of the PR-mutable surface entirely (org-level required workflow / a
   `workflows` ruleset rule pinned to a `sha`), so the gate's *content* is not editable from the
   branch under test.

3. Minimum acceptable if neither is adopted: amend `rulesets/README.md:17` so it does not imply
   the gate is tamper-proof. Replace the "only a genuine Actions check-run counts" framing with an
   explicit statement that the check *body* is defined by the PR head and is therefore trusted, and
   that reviewing the `ci.yml` diff is a manual, unenforced step.

## Warnings

### WR-01: The `passed -lt 40` floor is a magic number with 29 tests of slack

**File:** `.github/workflows/ci.yml:71-72`

**Issue:** The net48 leg currently runs **69** tests (verified: `TestResults/net48.trx` →
`total="69" passed="69"`). The gate's floor is `40`. Twenty-nine tests — more than the entire
`DbfFormatExceptionTests` suite (22 methods) or the whole of `KnownDefectsTests` (9) plus
`EdgeCaseTests` (12) — can silently stop being discovered on the net48 leg and the gate still
greens. The floor was presumably chosen as "comfortably below the current count," which is exactly
the property that makes it a poor tripwire: it degrades into a no-op as the suite grows, and it
never catches the realistic failure (a subset of tests vanishing), only the catastrophic one.

**Fix:** Tighten the floor and tie it to reality, with a comment that makes bumping it part of the
job of adding tests:

```powershell
# Floor tracks the actual net48 discovery count (69 as of 2026-07-14). Raise it when you add
# tests; a DROP below it means tests stopped being discovered, which is a failure, not a pass.
$floor = 65
if ($passed -lt $floor -or $failed -ne 0) { ... }
```

Better still, combine with CR-01's `TreatNoTestsAsError` so the floor is the *second* line of
defense rather than the only one.

---

### WR-02: The TRX assertion ignores `error`, `timeout`, `aborted`, `notExecuted`, `inconclusive`

**File:** `.github/workflows/ci.yml:66-74`

**Issue:** The gate reads only `total`, `passed`, `failed`. The TRX `Counters` element carries
`error`, `timeout`, `aborted`, `passedButRunAborted`, `notExecuted`, `inconclusive`, `notRunnable`
as well. A run that aborts partway, or where the adapter reports tests as `error`/`notRunnable`
rather than `failed`, can satisfy `passed >= 40 && failed == 0`. It is also never checked that
`total == executed == passed`, so a run with 69 total / 41 executed / 41 passed / 0 failed reads as
a pass.

Today the preceding `dotnet test` step's non-zero exit usually masks this (the gate step has no
`if: always()`, so it only runs when the test step already succeeded) — which means the gate's
logic is currently redundant for precisely the scenarios it was written to catch, and will become
load-bearing the moment anyone adds `continue-on-error` or reorders steps. Verify the counters
properly rather than relying on that accident.

**Fix:**

```powershell
$c = $trx.TestRun.ResultSummary.Counters
$total = [int]$c.total; $executed = [int]$c.executed; $passed = [int]$c.passed
$bad = [int]$c.failed + [int]$c.error + [int]$c.timeout + [int]$c.aborted +
       [int]$c.notExecuted + [int]$c.notRunnable + [int]$c.passedButRunAborted +
       [int]$c.inconclusive
Write-Host "net48 counters: total=$total executed=$executed passed=$passed bad=$bad"
if ($passed -lt $floor -or $bad -ne 0 -or $executed -ne $total -or $passed -ne $total) {
  Write-Error "Anti-false-green gate FAILED: total=$total executed=$executed passed=$passed bad=$bad (floor: $floor)"
  exit 1
}
```

(Credit where due: the *missing/malformed TRX* paths already fail closed correctly — `Test-Path`
handles absent, the `[xml]` cast throws under pwsh's default `$ErrorActionPreference = 'Stop'` for
malformed XML, and a missing `Counters` node yields `[int]$null = 0`, which trips the floor. That
part is right.)

---

### WR-03: `init` → `set` on `FieldSpec` weakened immutability further than net48 requires

**File:** `DbfToolsTests/Fixtures/DbfFileBuilder.cs:24-27`

**Issue:** The four `init` accessors on `FieldSpec` were downgraded to `set` for the net48 leg.
The underlying compiler error (`CS0518: IsExternalInit is not defined`) is real — netstandard2.0 /
net48 has no `System.Runtime.CompilerServices.IsExternalInit` in the BCL — but the fix is a
five-line internal polyfill, not surrendering the language feature. As written, `FieldSpec` is now
freely mutable after construction on *both* TFMs, including net8.0 where `init` worked fine.
Nothing mutates it today, so this is not a live bug; it removes a compile-time guarantee from the
type that is the source of truth for every synthetic fixture's on-disk layout.

**Fix:** Add the polyfill and restore `init`:

```csharp
// DbfToolsTests/Fixtures/IsExternalInit.cs
#if !NET5_0_OR_GREATER
namespace System.Runtime.CompilerServices
{
    // net48/netstandard2.0 have no IsExternalInit in the BCL; the C# compiler only requires the
    // type to exist. Declaring it here re-enables `init` accessors on the net48 leg.
    internal static class IsExternalInit { }
}
#endif
```

Then revert lines 24-27 to `{ get; init; }`.

---

### WR-04: `DbfFileBuilder` can emit a record whose byte count disagrees with the `recordLen` it wrote

**File:** `DbfToolsTests/Fixtures/DbfFileBuilder.cs:97` and `:210-247`, `:275-285`

**Issue:** `Build()` computes the on-disk `recordLen` from the *declared* field lengths:

```csharp
int computedRecordLen = 1 + _fields.Sum(f => (int)f.Len);   // line 97
```

but `EncodeField` ignores `field.Len` for three of the six supported types:

- `'D'` (line 224) always emits exactly 8 bytes (`yyyyMMdd`), whatever `Len` says.
- `'L'` (line 230) always emits exactly 1 byte.
- `'T'` (line 238) always emits exactly 8 bytes.

So `WithField("WHEN", 'D', 10)` writes a header claiming a 10-byte field and then emits 8 bytes,
silently shifting every subsequent field and every subsequent record. Separately, `PadLeftAscii`
(line 277) truncates an over-long numeric to its **rightmost** `width` characters — `12345` in a
`Len = 3` field silently becomes `345`, a plausible-looking but wrong value rather than an obvious
error.

This matters more than a normal test-helper nit: `DbfFileBuilder` is the oracle for the whole
fixture suite, including `OffsetSensitivityTests` and `DbfFormatExceptionTests`, which exist to
assert what the parser does with *deliberately* malformed files. A builder that can produce
*accidentally* malformed files makes those tests assert something other than what their author
believes, in a way no assertion will catch.

**Fix:** Make the invariant explicit in `Build()`, so an inconsistent field spec fails loudly at
fixture-construction time rather than producing a quietly-wrong file. The deliberate-corruption
path already has its own escape hatches (`OverrideRecordLen`, `FlipByte`), so this costs nothing:

```csharp
byte[] encoded = EncodeField(_fields[i], value);
if (encoded.Length != _fields[i].Len)
{
    throw new InvalidOperationException(
        $"Field '{_fields[i].Name}' (type '{_fields[i].Type}') declares Len={_fields[i].Len} but " +
        $"encoded to {encoded.Length} bytes. The emitted record stride would not match the " +
        $"recordLen written to the header. Use OverrideRecordLen/FlipByte for deliberate corruption.");
}
ms.Write(encoded, 0, encoded.Length);
```

And have `PadLeftAscii`/`PadRightAscii` throw on overflow rather than truncate (a caller who wants
truncation can pre-truncate the string).

---

### WR-05: The net48 "runtime proof" does not pin or record the bitness it ran under

**File:** `.github/workflows/ci.yml:55`; `DbfToolsTests/DbfToolsTests.csproj:3-11`

**Issue:** The net48 leg is built AnyCPU with no `PlatformTarget` and no `--arch` / RunSettings
`<TargetPlatform>`, so the .NET Framework testhost architecture is whatever vstest defaults to
(historically x86 for AnyCPU net4x assemblies) rather than the bitness of the actual consumer.
Crossbow is x64 (per CLAUDE.md, x64 is the primary platform).

I do not believe this changes any result today — `DBFHeader` and `FieldDescriptor` are
`Pack = 1` with fixed-width fields and no `IntPtr`, so `Marshal.SizeOf` and every offset are
bitness-invariant, which is exactly why removing `PlatformTarget x64` from the library was correct.
But the deliverable being claimed is a *runtime* proof under the real desktop CLR, on the strength
of which Phase 4 deletes the fallback. Right now that proof does not state which CLR bitness it
holds for, and nothing would tell you if the answer changed.

**Fix:** Pin it and record it, so the TRX is self-describing:

```yaml
run: dotnet test DbfToolsTests/DbfToolsTests.csproj -c Release --no-build -f net48 --arch x64 ...
```

plus a one-line assertion in the suite that lands in the TRX:

```csharp
[TestMethod]
public void Net48Leg_RunsUnderExpectedRuntimeAndBitness()
{
#if NETFRAMEWORK
    Assert.AreEqual(8, IntPtr.Size, "net48 runtime proof must run in a 64-bit testhost (Crossbow is x64).");
#endif
}
```

## Info

### IN-01: `rulesets/README.md` never records the ruleset id it exists to document

**File:** `rulesets/README.md:41-68`
**Issue:** Every command uses a literal `RULESET_ID` placeholder. The applied id is `18937828`
(confirmed via `gh api repos/jbailey2900/DbfTools/rulesets`). The README's stated purpose is to be
"the reproducible source of truth" for server-side state; the break-glass procedure in particular
should be copy-pasteable at 2am, not require a lookup first.
**Fix:** Record `RULESET_ID=18937828` at the top of the Apply/Verify section (with a note that it
is regenerated on re-`POST`), or add a one-liner that resolves it:
`RULESET_ID=$(gh api repos/jbailey2900/DbfTools/rulesets --jq '.[] | select(.name | startswith("master:")) | .id')`.

---

### IN-02: The `enforcement=disabled` escape hatch sends a partial body to a replace-shaped endpoint

**File:** `rulesets/README.md:60-68`
**Issue:** `gh api .../rulesets/ID --method PUT -f enforcement=disabled` omits `rules`,
`conditions`, and `bypass_actors`. Whether GitHub treats the omitted fields as "unchanged" or
"empty" is not obvious from the endpoint's shape, and this is documented as the break-glass
procedure — the moment you least want to discover that it silently dropped every rule.
**Fix:** Either verify the behavior once against a throwaway ruleset and note the result in the
README, or make the hatch obviously safe by round-tripping the full document:
`jq '.enforcement="disabled"' rulesets/master.json | gh api .../rulesets/$RULESET_ID --method PUT --input -`.

---

### IN-03: `EncodeField` uses `BitConverter.GetBytes` for `'T'`, reintroducing host-endianness dependence

**File:** `DbfToolsTests/Fixtures/DbfFileBuilder.cs:239-240`
**Issue:** The file defines `WriteInt16LE`/`WriteInt32LE` (lines 287-299) specifically so the DBF
byte order is explicit and host-independent, then uses `BitConverter.GetBytes` — which follows
`BitConverter.IsLittleEndian` — for the two 32-bit halves of a timestamp field. Harmless on every
runner this will realistically see, but it is the one place the explicit-LE discipline is broken,
in the file whose whole job is byte-exactness.
**Fix:** Write into a `MemoryStream`/buffer via the existing helpers, or wrap with an explicit
`if (!BitConverter.IsLittleEndian) Array.Reverse(...)`.

---

### IN-04: `FormatNumeric` ignores the computed format string for integral values

**File:** `DbfToolsTests/Fixtures/DbfFileBuilder.cs:259-272`
**Issue:** `format` (`"F2"` etc., line 261) is applied to `decimal`/`double`/`float` but not to the
`int or long or short or byte` arm (line 270), which falls through to `Convert.ToString`. So
`WithField("AMT", 'N', 10, 2)` + `WithRecord(false, 5)` emits `"5"`, not `"5.00"` — the declared
decimal count is not honored for integral inputs. Parses back to the same value, so it is not a
bug, but it is an inconsistency in a fixture builder whose output is asserted byte-for-byte
elsewhere.
**Fix:** Route integral types through the same `format`: `int or long or short or byte =>
Convert.ToDecimal(value).ToString(format, CultureInfo.InvariantCulture)`.

---

### IN-05: `WithField` name validation does not actually enforce ASCII

**File:** `DbfToolsTests/Fixtures/DbfFileBuilder.cs:58-61`
**Issue:** `Encoding.ASCII.GetByteCount(name)` returns 1 byte per char for non-ASCII input (the
ASCII encoder maps unmappable chars to `?` rather than throwing), so `WithField("café", ...)`
passes the check and is silently written as `caf?`. The error message promises "1-11 ASCII bytes."
**Fix:** Validate explicitly — `if (name.Any(c => c > 0x7F)) throw new ArgumentException(...)` —
or use `Encoding.GetEncoding("ascii", EncoderFallback.ExceptionFallback, ...)`.

---

_Reviewed: 2026-07-14T16:20:00Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
