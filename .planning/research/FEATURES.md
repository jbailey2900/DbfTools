# Feature Research

**Domain:** Hardening + packaging an existing .NET binary-parsing library for private, single-consumer distribution
**Researched:** 2026-07-13
**Confidence:** HIGH (testing patterns, MSBuild/CI mechanics); MEDIUM (judgment calls on what's ceremony at this scale — those are explicitly reasoned, not just asserted)

## Scope Note

This is a brownfield hardening milestone with a narrow, already-decided scope (see PROJECT.md). This
document does **not** propose new DBF parsing capabilities. It answers: given the library already
works, what does "production-grade, versioned .NET library" actually require to be true — and what's
just decoration at the scale of one author shipping one private package to one consumer they also
control?

Every recommendation below is calibrated to that scale. Where a practice is genuinely valuable in a
10-contributor OSS project but not here, it's called out explicitly as an anti-feature — not silently
omitted, per the brief's instruction to be honest rather than smuggle in ceremony.

---

## Feature Landscape

### Table Stakes (Non-Negotiable for "Hardened")

Missing these means the milestone's own definition of done ("hardened, production-grade, versioned")
is not met — independent of team size.

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| Synthetic byte-level fixtures covering every field type (N, C, D, F, L, T) + deleted-record skip + multi-record files | This is THE correctness oracle now that real Aloha data can't be committed. Without it, "hardened" is just a word — nothing verifies the parser is right, only that it doesn't crash. | MEDIUM | One-time builder-class cost (see below), then LOW per additional case. |
| Stop swallowing exceptions in `ReadDbf<T>()`; let errors propagate | Already a locked decision. A parser that silently returns `[]` on corruption is the textbook "hardened" anti-pattern — callers can't distinguish "empty file" from "broke halfway through." | LOW | Remove the catch block; decide what specific exception type surfaces (see API quality section). |
| Bounds-checked binary reads | Already locked. A bad `headerLen`/`recordLen`/field-length value must throw a clear exception, not read adjacent heap/file bytes into a field value. | LOW–MEDIUM | Check buffer length before every `Marshal`/array slice; wrap in a named exception, not a generic one. |
| `List<FieldDescriptor>` instead of `ArrayList` | Already locked. Untyped collections in a "modern" public API in 2026 is an instant credibility loss and forces casts at every call site. | LOW | Mechanical change; update the 2 known call sites. |
| Nullable reference types enabled (`<Nullable>enable</Nullable>`) | Fully supported on `netstandard2.0` with a current SDK/LangVersion. A 2026 library shipping without nullable annotations reads as abandoned or pre-2019. Gives Crossbow compiler-checked null contracts on `ReadDbf<T>` results. | LOW–MEDIUM | Reflection-heavy code (`PropertyInfo.SetValue`, generic `T`) needs care — expect some legitimate `!`/nullable-forgiving spots. |
| XML doc comments on all public members | The package's *only* documentation surface is what IntelliSense shows — there is no separate docs site and doesn't need one. Missing docs on a public method is the single cheapest "looks unfinished" signal. | LOW–MEDIUM | Enable `<GenerateDocumentationFile>`; treat CS1591 as a warning, not an error (see anti-features). |
| A defined exception contract (specific exception type(s) for format/read failures, not bare `Exception`) | Crossbow needs to distinguish "this file is corrupt" from "this is a bug in the library" from "file not found." Bare `catch (Exception)` at the call site is what's being removed — don't replace it with an equally generic throw. | LOW–MEDIUM | One custom type (e.g. `DbfFormatException`) covers header/field/bounds failures; let `FileNotFoundException`/`ArgumentException` surface unwrapped for their natural cases. |
| Public API surface trimmed deliberately at v1.0.0 | Breaking changes are permitted for this release only because both ends are controlled by one author. That's exactly the moment to decide what's actually public (do `DbfHeader`/`FieldDescriptor` need to be public types, or just `DbfReader`'s two static methods?) — after v1.0.0 ships, every public member is a compatibility promise again. | LOW | One-time audit pass; no new code, just `internal` vs `public` decisions. |
| README embedded in the package (`<PackageReadmeFile>`) | Shows on the GitHub Packages package page. A package with no description is indistinguishable from an abandoned upload. | LOW | The repo README already needs writing past its current one line; reuse it. |
| A stated license (even "proprietary / internal use only") | Cheap insurance against ambiguity if repo visibility or ownership ever changes; costs one file. | LOW | `<PackageLicenseExpression>` or `<PackageLicenseFile>`. |
| Embedded PDB + SourceLink | Lets the author step from Crossbow into DbfTools source at the exact matching commit while debugging — a real, frequent workflow for one person maintaining both repos, not a hypothetical. GitHub Packages has no separate symbol server, so embedded PDB (not `.snupkg`) is the right mechanism. | LOW | `<DebugType>embedded</DebugType>` + `PublishRepositoryUrl`/`EmbedUntrackedSources` + `Microsoft.SourceLink.GitHub` package. A handful of MSBuild lines. |
| Deterministic build (`ContinuousIntegrationBuild=true` in CI only) | Directly serves the milestone's own Core Value statement — "builds from a clean checkout with no manual steps," reproducibly. `Deterministic=true` is already the SDK default; only `ContinuousIntegrationBuild` needs a CI-conditioned flag. | LOW | Gate on `$(GITHUB_ACTIONS)`; never set locally or the debugger loses source mapping. |
| CHANGELOG.md, hand-maintained | Breaking changes are landing at v1.0.0 and will keep happening at a private package's pace. This is the author's own memory of "why did v1.2 change" six months from now — cheap and genuinely useful even solo. | LOW | Plain "Keep a Changelog" style file, updated by hand per tag. No automation needed (see anti-features). |
| CI: build + test on every push/PR; pack + publish on tag | Already locked. This is the actual mechanism that makes "properly versioned dependency" true instead of aspirational. | LOW–MEDIUM | Standard GitHub Actions workflow; version derived directly from the git tag string. |
| Dependabot for NuGet | Free, zero-maintenance GitHub-native feature — a checkbox, not a pipeline. With the core library trimmed to BCL-only (removing `CommandLineParser`), there's almost nothing to scan, which is exactly why it costs nothing to turn on. | LOW | One `.github/dependabot.yml` file. |
| Optional local integration tests, filtered out of CI by category (not just runtime skip) | Real Aloha data can never be committed, but a real-data smoke test still has value for the author. The robust pattern is CI never *attempting* the test (via `--filter`), with a runtime existence-check + `Assert.Inconclusive` as a second layer for local devs. | LOW–MEDIUM | See detailed pattern below — and the MSTest version-pinning gotcha it depends on. |

### Differentiators (Real Value, Genuinely Optional Here)

These are worth doing but are judgment calls, not requirements — include if time allows, skip without
guilt if not.

| Feature | Value Proposition | Complexity | Notes |
|---------|--------------------|------------|-------|
| Public API approval testing (`PublicApiGenerator` + a snapshot/`Verify` check) | Catches accidental public-API changes slipping through a PR before they ship. Real value on a team or an OSS project with reviewers who aren't the API author. | MEDIUM | Setup + an ongoing baseline file to maintain on every intentional API change. For one author who *is* the only reviewer and controls the only consumer, this mostly catches mistakes the author would also catch by... using the library. Marginal payoff here — see anti-features for the explicit call. |
| Windows + Linux CI matrix (vs. Windows-only) | Catches accidental platform-coupling (path separators, culture-sensitive parsing, case-sensitivity assumptions) cheaply since `ubuntu-latest` runners are fast and free on GitHub Actions. | LOW | Real payoff is limited: the only actual consumer (Crossbow) is net48-Windows-only, so Linux has never been a real target. Worth adding *if* it's a two-line matrix addition; not worth engineering around. |
| `dotnet format --verify-no-changes` as a CI gate | Keeps style consistent without manual review nitpicking. | LOW | Only valuable if the author actually wants to be told "no" by CI over formatting. Given it's a solo repo, an `.editorconfig` + IDE auto-format achieves the same outcome without a build that can fail on whitespace. Recommend: enable analyzers as warnings; skip the hard format gate (see anti-features). |
| A `Stream`-accepting core parse path underneath the `string path` convenience API | The single biggest thing that would make binary-parser tests *cheaper* to write — construct fixture bytes in memory, hand a `MemoryStream` to the parser, no temp-file I/O. Today's public API only accepts a path, so tests must round-trip through a real temp file. | MEDIUM | This is an API-surface change, so it belongs in the same v1.0.0 breaking-change window. Not required — writing to a temp file for each test also works and is what the recommended fixture builder does by default — but it removes I/O flakiness/cleanup from the test suite entirely if added. |

### Anti-Features (Looks Professional, No Payoff At This Scale)

Every one of these is a real, legitimate practice for a public OSS library with external contributors.
None of them pay for their maintenance cost for one author shipping one private package to one
consumer they also control. Listed with the alternative that gets the same real benefit for less cost.

| Feature | Why It Looks Right | Why It's Not Worth It Here | Alternative |
|---------|---------------------|------------------------------|-------------|
| `[Obsolete]` deprecation shims / parallel back-compat APIs | Standard OSS practice — never break consumers without warning. | Breaking changes are explicitly permitted this milestone precisely because the author controls the only consumer and updates it in lockstep. An Obsolete shim adds transitional code that will only ever be used for the zero-day gap between publishing DbfTools and updating Crossbow. | Just break the API and fix Crossbow's call sites in the same work session. |
| Automated changelog generation (conventional commits + semantic-release / commitlint) | Removes "forgot to update the changelog" risk on teams. | Enforcing commit-message conventions and running a release-automation tool is real ongoing ceremony (commit hooks, tooling config, occasional tool-version breakage) for a project that tags releases by hand a few times a year. | Hand-write CHANGELOG.md entries when cutting a tag — it's one paragraph, and the author already knows what changed because they wrote it. |
| Nerdbank.GitVersioning / GitVersion for version calculation | Prevents manual version-string mistakes on teams with many contributors and branches. | Adds a dependency, a config file, and a mental model (height-based versioning, branch config) to solve a problem that doesn't exist here: the author picks the next SemVer number and types the tag. | Derive the package version directly from the git tag in the CI workflow (`dotnet pack /p:Version=${GITHUB_REF_NAME#v}` or equivalent) — one line, no dependency. |
| CodeQL / GitHub Advanced Security scanning | Standard for security-conscious OSS/enterprise repos. | The repo is **private**, so CodeQL/GHAS requires a paid GitHub Advanced Security license — real ongoing cost for a project whose own threat model (PROJECT.md) explicitly excludes hostile input. Buys protection against a threat that was deliberately ruled out. | Rely on the narrow threat model already documented; if that threat model is ever wrong (see flagged risk below), revisit then — don't pay for it preemptively. |
| Hard-enforced code coverage % gate in CI (e.g., "fail build if <80%") | Looks rigorous, gives a single number to point to. | A coverage percentage on reflection-heavy, type-converter-heavy code is trivially gameable (a test that calls every method once with valid input hits high coverage while testing nothing about correctness) and isn't the real signal here. The real signal is "does every field type + edge case have a golden-value assertion," which a percentage can't tell you. | Keep `coverlet.collector` for visibility (it's already installed), but gate on the fixture-completeness checklist (one test group per field type + deleted-record + multi-record + boundary cases), not a number. |
| Full contribution scaffolding (CONTRIBUTING.md, issue templates, PR templates, CODE_OF_CONDUCT.md) | Table stakes for any OSS project expecting outside contributors. | Zero external contributors exist or are expected for a private single-consumer package. This is pure ceremony with no audience. | Skip entirely. Revisit only if the repo ever goes public or gains a second consumer/contributor. |
| Separate `.snupkg` symbol package | Standard nuget.org publishing practice. | GitHub Packages doesn't run a symbol server equivalent to nuget.org's — a separately published `.snupkg` has nowhere useful to go for this consumer. | Embedded PDB (`<DebugType>embedded</DebugType>`) achieves the same debugging outcome in a single artifact, already listed under table stakes. |
| `dotnet format` as a hard CI failure gate | Enforces consistent style without human review overhead. | For a solo repo, the "reviewer" who'd be annoyed by inconsistent formatting is the same person who wrote it — a build that fails over whitespace is friction with no second person to protect from disagreement. | Enable analyzers as warnings (real bug-catching value, e.g. would have flagged the bounds-checking gap) and use editor auto-format; don't fail the build over style. |
| Multi-targeting `net8.0` alongside `netstandard2.0` | "Best practice" is often cited as targeting the newest TFM plus a compat shim for reach. | Already explicitly out of scope in PROJECT.md — `netstandard2.0` alone already serves both the net48 consumer and any modern .NET use, and multi-targeting only pays off if there's a proven need for TFM-specific code paths (e.g. `Span<T>` perf work), which doesn't exist today. | Ship single-TFM `netstandard2.0`; revisit only if a real performance or API need for net8-specific code appears. |

---

## Detailed Guidance by Question Area

### 1. Testing a binary parser — concrete patterns

**The core problem this milestone must solve:** a silently-wrong byte offset is the single most
dangerous class of bug in a struct-marshalled binary parser, and it is exactly the kind of bug that a
"happy path, one file, assert Count > 0" test (today's actual test) cannot catch. Two design choices
make the difference between fixtures that would catch this and fixtures that wouldn't:

**a) Never use homogeneous/repeating test data.** If every field in a test fixture happens to contain
`"TEST"` or `0` or the same string, an off-by-N byte-offset bug can shift field boundaries and still
produce a passing assertion, because adjacent fields look identical. Use **distinct, position-tagged
sentinel values** per field: `FIELD1="AAAA"`, `FIELD2="BBBB"`, `FIELD3="1111"`. An offset bug then
produces a *visibly wrong* value (e.g. field 2 reads back as `"AAAB"` or `"BBB1"`) instead of an
accidental pass.

**b) Always test multi-record files, not just single-record files.** A wrong `recordLen` or a wrong
field-length sum can still produce a correct *first* record by coincidence (there's nothing after it
to misalign), and only shows up starting at record 2. Every fixture with more than one field type
should have at least 2–3 records, including one deleted record (`0x2A` marker) interleaved between
live ones — this catches "skip" logic that shifts the read cursor instead of correctly advancing past
the deleted record.

**Fixture construction — build a small internal test-only builder, not literal byte arrays inline:**

```csharp
// Test-only helper — lives in the test project, not the library
internal sealed class DbfFileBuilder
{
    private readonly List<(string Name, char Type, byte Length, byte Decimals)> _fields = new();
    private readonly List<(bool Deleted, string[] Values)> _records = new();

    public DbfFileBuilder AddField(string name, char type, byte length, byte decimals = 0)
    {
        _fields.Add((name, type, length, decimals));
        return this;
    }

    public DbfFileBuilder AddRecord(params string[] values)
    {
        _records.Add((Deleted: false, values));
        return this;
    }

    public DbfFileBuilder AddDeletedRecord(params string[] values)
    {
        _records.Add((Deleted: true, values));
        return this;
    }

    public byte[] Build()
    {
        int recordLen = 1 + _fields.Sum(f => (int)f.Length); // +1 deleted-flag byte
        int headerLen = 32 + (_fields.Count * 32) + 1;       // +1 for 0x0D terminator

        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);

        // --- 32-byte header ---
        w.Write((byte)0x03);                       // version: dBASE III, no memo
        w.Write((byte)126); w.Write((byte)7); w.Write((byte)13); // YY/MM/DD (arbitrary)
        w.Write((uint)_records.Count(r => !r.Deleted is false || true)); // numRecords = total rows written
        w.Write((ushort)headerLen);
        w.Write((ushort)recordLen);
        w.Write(new byte[20]);                      // reserved

        // --- field descriptors (32 bytes each) ---
        foreach (var f in _fields)
        {
            var nameBytes = new byte[11];
            Encoding.ASCII.GetBytes(f.Name.PadRight(11, '\0').Substring(0, 11)).CopyTo(nameBytes, 0);
            w.Write(nameBytes);
            w.Write((byte)f.Type);
            w.Write(new byte[4]);                   // reserved / field address (unused by reader)
            w.Write(f.Length);
            w.Write(f.Decimals);
            w.Write(new byte[14]);                  // reserved
        }
        w.Write((byte)0x0D);                        // field descriptor terminator

        // --- records ---
        foreach (var (deleted, values) in _records)
        {
            w.Write(deleted ? (byte)0x2A : (byte)0x20);
            for (int i = 0; i < _fields.Count; i++)
            {
                string raw = i < values.Length ? values[i] : string.Empty;
                var bytes = Encoding.ASCII.GetBytes(raw.PadRight(_fields[i].Length).Substring(0, _fields[i].Length));
                w.Write(bytes);
            }
        }
        w.Write((byte)0x1A);                        // EOF marker

        return ms.ToArray();
    }

    // Convenience for the current path-only public API surface
    public string WriteToTempFile()
    {
        var path = Path.GetTempFileName();
        File.WriteAllBytes(path, Build());
        return path;
    }
}
```

This is deliberately hand-rolled rather than pulled from a NuGet fixture-generation package — the
whole point is that the test suite encodes an independent, from-spec understanding of the DBF byte
layout, so a bug in the *production* struct layout doesn't also exist in the *test* builder by
copy-paste. Delete the temp file in `[TestCleanup]`/`Dispose`.

**Table-driven tests over field types** (MSTest `[DataRow]`, or the xUnit `[Theory]/[InlineData]`
equivalent if xUnit is preferred — either works with the builder above):

```csharp
[DataTestMethod]
[DataRow('N', "  123", (byte)5, (byte)0, 123L)]
[DataRow('N', " -45 ", (byte)5, (byte)0, -45L)]
[DataRow('F', "3.14", (byte)8, (byte)2, 3.14)]
[DataRow('L', "Y",    (byte)1, (byte)0, true)]
[DataRow('L', "N",    (byte)1, (byte)0, false)]
[DataRow('L', " ",    (byte)1, (byte)0, false)]   // unset logical — current behavior must be pinned down explicitly
[DataRow('D', "20260713", (byte)8, (byte)0, "2026-07-13")]
[DataRow('C', "hello",    (byte)10, (byte)0, "hello")]      // trailing pad-space trimmed
[DataRow('C', "  lead",   (byte)10, (byte)0, "  lead")]     // leading space preserved (pins current trim behavior)
public void FieldType_ParsesToExpectedClrValue(char type, string raw, byte len, byte dec, object expected)
{
    var path = new DbfFileBuilder()
        .AddField("F1", type, len, dec)
        .AddRecord(raw)
        .WriteToTempFile();
    try
    {
        var result = DbfFieldReader... /* or whichever entry point exercises the converter under test */;
        Assert.AreEqual(expected, result);
    }
    finally { File.Delete(path); }
}
```

**Round-trip vs. golden-value — this library is read-only, so "round trip" in the write/read-symmetry
sense doesn't apply.** The correct analogue is: hand-construct bytes with a *known, independently
derived* expected value (as above), parse, assert equality against the constant you wrote down before
running the code. That is a golden-value test, and for a reader-only library it is the entire
correctness oracle — there is no writer to round-trip against, and there shouldn't be one added just
to enable a round-trip test style (that would be new scope, explicitly out of bounds this milestone).

**Boundary/edge fixtures worth having at least one test each for:**
- Zero records (numRecords = 0) — must return an empty collection, not throw.
- Every field type present in one record, each with a distinct sentinel.
- A field descriptor set that ends right at the `0x0D` terminator (last-field boundary).
- A 1-byte-length field and a max-practical-length field (boundary of the read buffer).
- A deleted record as the *first* record, the *last* record, and interleaved mid-file.
- A record whose numeric field is all spaces (empty numeric) — pins down whatever the "no value"
  behavior should be (0? null? currently probably whatever `TryParse` defaults to).
- Deliberately malformed input for the new bounds-checking code: a `recordLen`/`headerLen` that
  doesn't match the actual field descriptor sum — must throw the new format exception, not read
  garbage.

### 2. Optional integration tests against real local data

Two layers, used together, because they cover different failure modes:

**Layer 1 — CI never attempts it (the robust layer).** Tag integration tests with a category and
filter by category in the CI workflow's `dotnet test` invocation:

```csharp
[TestClass]
[TestCategory("RequiresLocalData")]
public class RealAlohaDataTests { /* ... */ }
```

```bash
dotnet test --filter "TestCategory!=RequiresLocalData"
```

This guarantees CI never depends on runtime pass/fail/inconclusive semantics for a test it can't
possibly satisfy — it simply never runs it.

**Layer 2 — graceful runtime skip for local devs (belt-and-suspenders).** Inside the test, check for
an environment variable pointing at a real-data directory (never a hardcoded path, never committed
data):

```csharp
[TestMethod]
public void ReadDbf_AgainstRealAlohaTable_ParsesWithoutError()
{
    var dir = Environment.GetEnvironmentVariable("DBFTOOLS_LOCAL_DATA_DIR");
    if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
    {
        Assert.Inconclusive("DBFTOOLS_LOCAL_DATA_DIR not set or missing; skipping real-data smoke test.");
        return;
    }
    // ... exercise against real files in `dir`
}
```

**Flagged gotcha (verified current as of 2026):** a regression in MSTest 3.8.2 changed
`Assert.Inconclusive` in `ClassInitialize` to fail the build rather than mark the test skipped —
behavior that had been stable since MSTest v2. Pin the MSTest package version deliberately and
confirm `Inconclusive` still yields a non-failing "skipped" outcome in this project's actual test
runner/CI combination before relying on it; if it doesn't, Layer 1 (category filtering) is what
actually keeps CI green regardless — which is another reason Layer 1 is the one to treat as the real
table-stakes mechanism and Layer 2 as a local-dev convenience on top.

### 3. API quality

Covered largely in the Table Stakes table above. Summary of the specific judgment calls:

- **Exception contract:** one purpose-built exception type (e.g. `DbfFormatException`) for
  header/field/bounds failures the new validation code detects; let `FileNotFoundException` and
  argument-validation exceptions (`ArgumentNullException`/`ArgumentException` for null/empty path)
  surface as their natural BCL types rather than being wrapped. Do not introduce a whole exception
  hierarchy — one custom type plus the BCL's own is enough for this API's actual surface.
- **Nullability:** table stakes, tractable on `netstandard2.0`. Expect the reflection-based
  `ReadDbf<T>()` mapping code to need a few deliberate `#nullable disable`/forgiving-operator spots
  around `PropertyInfo`/boxed values — don't fight the type system there, annotate honestly.
- **Public API surface discipline:** the real leverage point is *now*, before v1.0.0 ships, because
  every public member shipped in v1.0.0 becomes a compatibility promise for v1.1+ even though breaking
  changes are permitted this one time. Audit `DbfHeader`, `FieldDescriptor`, and any other
  incidentally-public types and make anything Crossbow doesn't actually consume `internal`.
- **`[Obsolete]`:** anti-feature this milestone (see table) — don't build transitional shims for a
  same-author, lockstep-updated consumer.
- **Public API approval testing (PublicApiGenerator/Verify or `Microsoft.CodeAnalysis.PublicApiAnalyzers`):**
  differentiator, not table stakes. Genuinely useful when a PR reviewer who isn't the API's author
  needs an automated tripwire for accidental public surface changes. Here, the author is the only
  reviewer and the only consumer — the tripwire's job is already done by the author noticing when they
  edit a public signature. Worth adding later only if a second consumer or contributor appears.

### 4. Packaging table stakes

Covered in the Table Stakes table. The one sequencing note: SourceLink + embedded PDB +
`ContinuousIntegrationBuild` are a small, mutually-reinforcing MSBuild property cluster — implement
them together in one pass rather than piecemeal, since they share the same `PropertyGroup`/
`PackageReference` additions.

### 5. CI table stakes

Covered in the Table Stakes/Anti-Features tables. Net recommendation: a lean workflow with two
triggers (push/PR → build+test; tag push → build+test+pack+publish), a build matrix of at most
Windows-only (the real consumer's actual platform) with Linux as an optional cheap add rather than a
requirement, Dependabot on by default, analyzers on as warnings, and explicitly no `dotnet format`
hard-fail gate, no CodeQL, no coverage-percentage gate.

### 6. Private single-consumer vs. public OSS — the honest line

The single organizing principle across every "skip this" call above: **every anti-feature listed
exists to protect against a failure mode that requires a second person** — a contributor who didn't
write the code and needs a tripwire, a reviewer who needs an automated style referee instead of just
fixing it themselves, an unknown consumer who needs a deprecation warning instead of a Slack message.
None of those people exist for this project today. The moment one does (repo goes public, a second
consumer or contributor appears), several anti-features above (public API approval testing, CodeQL,
contribution scaffolding, `[Obsolete]` shims) flip back to genuinely worth adopting — they are not
wrong practices, they're practices scoped to a different team size than this one.

**Flagged risk, stated explicitly per instruction rather than silently deferred:** the narrowed threat
model (input files are trusted, come only from POS systems the author controls) is a reasonable and
explicit project decision, not something this research is second-guessing. But it is worth naming the
condition under which it would need revisiting: if a DBF file ever originates from a third party (a
POS vendor update, a client-provided export, a file downloaded rather than generated in-house), the
"trusted input" assumption silently stops holding and the bounds-checking-only depth (no fuzzing, no
resource-limit guards) would then be under-scoped for that input. This isn't a recommendation to add
fuzzing now — it's a tripwire condition to watch for later.

---

## Feature Dependencies

```
Synthetic byte-level fixtures (DbfFileBuilder)
    └──requires──> Bounds-checked reads + defined exception type
                       (fixtures need something specific to assert throws on malformed input)

Nullable reference types
    └──enhances──> XML doc comments
                       (nullable annotations + doc comments together are what IntelliSense actually shows)

Public API surface audit (internal vs public)
    └──must precede──> Public API approval testing (if ever added)
                       (no point snapshotting a surface that hasn't been deliberately decided yet)

SourceLink + embedded PDB + ContinuousIntegrationBuild
    └──share the same MSBuild PropertyGroup──> implement together, not sequentially

CI category-filtered integration tests
    └──requires──> Real-data fixture NOT committed to git
                       (the whole reason the filter/env-var pattern exists)

Tag-triggered pack+publish
    └──requires──> GitHub Packages private-repo restore auth solved
                       (publish alone doesn't help Crossbow if restore auth isn't also configured)
```

## MVP Definition

### Launch With (v1.0.0 — this milestone)

- [ ] `DbfFileBuilder`-style synthetic fixture infrastructure + table-driven tests per field type, deleted-record, multi-record, and boundary cases — this IS the hardening
- [ ] Exception swallowing removed; one custom exception type for format/bounds failures
- [ ] Bounds-checked reads
- [ ] `List<FieldDescriptor>` replacing `ArrayList`
- [ ] Nullable reference types enabled
- [ ] XML doc comments on public surface (warnings, not hard errors)
- [ ] Public API surface audited and trimmed before first publish
- [ ] README (with real content), LICENSE, CHANGELOG.md
- [ ] SourceLink + embedded PDB + deterministic CI build
- [ ] CI: build+test on push/PR, pack+publish on tag, version from tag string, Dependabot enabled
- [ ] Category-filtered optional local integration test against real Aloha data (skips cleanly in CI)
- [ ] GitHub Packages private-repo restore auth solved and documented (PAT + nuget.config) for every machine/CI runner that builds Crossbow

### Add After Validation (v1.x, only if a real trigger appears)

- [ ] `Stream`-accepting core parse path (add if fixture-writing-to-temp-file friction actually becomes a problem, not preemptively)
- [ ] Linux leg in the CI matrix (add if the library is ever actually run outside Windows)

### Future Consideration (v2+, only if project shape changes)

- [ ] Public API approval testing — if a second consumer or contributor appears
- [ ] `[Obsolete]` deprecation path — if a future breaking change can't be made in lockstep with Crossbow anymore
- [ ] CodeQL/security scanning — if the trusted-input threat model assumption ever stops holding (see flagged risk)

## Feature Prioritization Matrix

| Feature | User Value | Implementation Cost | Priority |
|---------|------------|----------------------|----------|
| Synthetic byte-level fixtures per field type | HIGH | MEDIUM | P1 |
| Exception contract fix (no swallowing) | HIGH | LOW | P1 |
| Bounds-checked reads | HIGH | LOW–MEDIUM | P1 |
| `List<T>` over `ArrayList` | MEDIUM | LOW | P1 |
| Nullable reference types | MEDIUM | LOW–MEDIUM | P1 |
| XML doc comments | MEDIUM | LOW–MEDIUM | P1 |
| Public API surface audit | MEDIUM | LOW | P1 |
| README/LICENSE/CHANGELOG | MEDIUM | LOW | P1 |
| SourceLink/embedded PDB/deterministic build | MEDIUM | LOW | P1 |
| CI build/test/pack/publish + Dependabot | HIGH | LOW–MEDIUM | P1 |
| Category-filtered local integration tests | MEDIUM | LOW–MEDIUM | P1 |
| GitHub Packages restore auth solved | HIGH | LOW–MEDIUM | P1 |
| `Stream`-based core API | LOW–MEDIUM | MEDIUM | P3 |
| Linux CI leg | LOW | LOW | P3 |
| Public API approval testing | LOW (at this scale) | MEDIUM | P3 |
| CodeQL/GHAS scanning | LOW (paid, narrow threat model) | MEDIUM–HIGH | P3 |

**Priority key:**
- P1: Must have for this milestone to be truthfully called "hardened, production-grade, versioned"
- P3: Deliberately deferred; revisit only if a stated trigger condition occurs (no P2 — this milestone's scope is binary: either it's part of hardening v1.0.0, or it's explicitly out of scope for now)

## Sources

- [GitHub Docs — Working with the NuGet registry](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry) — GitHub Packages NuGet auth requires a `read:packages` PAT for cross-repo restore; `GITHUB_TOKEN` alone only covers same-repo publish
- [GitHub community discussion #75561 — using GITHUB_TOKEN to restore from private registry](https://github.com/orgs/community/discussions/75561)
- [andrewlock.net — Preventing breaking changes in public APIs with PublicApiGenerator](https://andrewlock.net/preventing-breaking-changes-in-public-apis-with-publicapigenerator/)
- [GitHub — PublicApiGenerator/PublicApiGenerator](https://github.com/PublicApiGenerator/PublicApiGenerator)
- [NuGet — Microsoft.CodeAnalysis.PublicApiAnalyzers](https://www.nuget.org/packages/Microsoft.CodeAnalysis.PublicApiAnalyzers/) — records shipped/unshipped public API in tracked `.txt` files; alternative to PublicApiGenerator+Verify
- [dotnet/sourcelink README](https://github.com/dotnet/sourcelink/blob/main/docs/README.md) — deterministic builds on by default since .NET Core SDK 2.1.300 when `Deterministic` + `ContinuousIntegrationBuild` are both true; the latter must be CI-conditioned, never set locally
- [dotnet/roslyn issue #55860](https://github.com/dotnet/roslyn/issues/55860) — confirms `ContinuousIntegrationBuild` interacts with source path normalization; supports gating it strictly to CI
- [xunit.net — What's New in v3 (2025-08-14)](https://xunit.net/docs/getting-started/v3/whats-new) — xUnit v3 added native dynamic (runtime) test skipping; MSTest has no equivalent, relies on `Assert.Inconclusive`
- [microsoft/testfx issue #5226](https://github.com/microsoft/testfx/issues/5226) — MSTest 3.8.2 regression where `Assert.Inconclusive` started failing builds instead of marking tests skipped, as it had since MSTest v2 — direct justification for treating category-based CI filtering as the primary skip mechanism, not `Assert.Inconclusive` alone
- [microsoft/testfx issue #689](https://github.com/microsoft/testfx/issues/689) — "Inconclusive tests are treated like skipped tests," confirming the intended (pre-regression) behavior this project should verify against its pinned MSTest version

---
*Feature research for: hardening + packaging an existing single-consumer .NET binary-parsing library*
*Researched: 2026-07-13*
