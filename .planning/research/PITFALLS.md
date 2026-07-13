# Pitfalls Research

**Domain:** netstandard2.0 library retargeting + private GitHub Packages NuGet feed + .NET Framework 4.8 consumption + reflection-based binary parsing
**Researched:** 2026-07-13
**Confidence:** MEDIUM (web-verified against official GitHub/Microsoft docs and cross-checked issue threads; some items depend on facts about the Crossbow repo this research could not inspect directly — flagged inline)

Ranked by likelihood x severity. The first three sections are where this project actually fails if they're not handled.

---

## Critical Pitfalls

### Pitfall 1: Crossbow's project style (packages.config / non-SDK) can't reliably restore netstandard2.0

**What goes wrong:**
net48 has had *native* netstandard2.0 support since .NET Framework 4.7.1/4.7.2 (the `netstandard.dll` facade ships in the framework itself) — net48 is well above that bar, so the target framework is not the blocker. The actual blocker is almost always the **consumer's project format**. If Crossbow is an old-style csproj using `packages.config`:
- `packages.config` uses a flattened, non-transitive dependency model. It does not automatically pull in a netstandard2.0 package's transitive dependencies (`System.Buffers`, `System.Memory`, `System.Runtime.CompilerServices.Unsafe`, etc. — though `DbfTools` itself has none today, any future dependency does) or generate the binding redirects for them.
- Restore can succeed at build time and still fail at runtime with `Could not load file or assembly 'netstandard, Version=2.0.0.0'... Reference assemblies should not be loaded for execution` or similar FileLoadException — because `netstandard.dll` resolved to a *reference* assembly (from the packages folder or NuGet fallback folder) instead of the real facade shipped with the framework, or because no binding redirect exists for a mismatched version.
- "Automatic Binding Redirect Generation" (MSBuild property, on by default in newer templates) is opt-in based on which template/TFM the project was originally scaffolded with — an old net48 project may have it silently disabled.

**Why it happens:**
`packages.config` predates the PackageReference/transitive-dependency resolution model built for netstandard consumption. It was never designed for it; SDK-style projects with PackageReference handle this transparently.

**How to avoid:**
- Before touching DbfTools, open Crossbow's `.csproj` and check for `<Sdk>` at the top (SDK-style) vs. a full `<Project ToolsVersion=...>` header with a separate `packages.config` file (legacy).
- If legacy: migrate Crossbow to PackageReference at minimum (Visual Studio: right-click `packages.config` -> "Migrate packages.config to PackageReference"). This alone fixes most of the transitive-resolution and binding-redirect problems. Converting fully to SDK-style is not required for correctness, but PackageReference is.
- After migration, do a clean `nuget restore` / `dotnet restore` from a machine that has never had the old DLL, and actually run the app — build success does not prove runtime load success.
- If migration to PackageReference is refused/deferred, plan on manually maintaining `<bindingRedirect>` entries in `app.config` and re-testing after every DbfTools version bump.

**Warning signs:**
- Crossbow's project file has no `Sdk="Microsoft.NET.Sdk"` attribute.
- A `packages.config` file exists anywhere in the Crossbow repo.
- `app.config` has no `<runtime><assemblyBinding>` section, or one that's clearly stale/hand-written.
- Restore succeeds but the app throws `FileNotFoundException`/`FileLoadException` for `netstandard`, `System.Runtime`, or similarly-named assemblies the very first time `DbfReader` is called (lazy JIT means it won't surface at startup).

**Phase to address:**
Should be the *first* verification gate in the phase that wires Crossbow to the new package — before any DbfTools API/behavior work is considered "done." This is a go/no-go check, not a nice-to-have: if this doesn't work, the milestone's Core Value ("Crossbow builds from a clean checkout with no manual DLL steps") is unmet regardless of everything else.

---

### Pitfall 2: Private GitHub Packages auth fails in ways that look like a NuGet bug, but aren't

**What goes wrong:** Several distinct failure modes, all producing "401 Unauthorized" or "unable to load service index":
1. **Wrong token type.** GitHub Packages for NuGet only supports **classic** PATs — fine-grained PATs do not (yet) support package operations. A fine-grained token will fail silently/confusingly.
2. **Wrong scope.** Restoring (reading) from a private repo's package feed needs `read:packages` at minimum; if the repo is private, the classic PAT also effectively needs `repo` scope (GitHub ties private-package read access to repo access). Publishing needs `write:packages` (which includes `read:packages`).
3. **GITHUB_TOKEN scope boundary.** In GitHub Actions, the automatic `GITHUB_TOKEN` can publish/read packages **only within the same repository/workflow run**. It **cannot** access packages hosted in a *different* private repo. Since DbfTools and Crossbow are (or will be) separate repos, Crossbow's CI **must** use a manually-created classic PAT stored as a repo secret — `GITHUB_TOKEN` alone will not work for Crossbow's restore.
4. **SSO-gated orgs.** If either repo's org enforces SAML SSO, a classic PAT must be explicitly authorized for that org or it's rejected even with correct scopes (not applicable to a personal account, but worth checking if either repo ever moves under an org).
5. **nuget.config source-name mismatch / wrong URL shape.** The source name used in `dotnet nuget add source ... --name X` must match exactly what's referenced elsewhere (some tooling is picky about a trailing `/index.json`).
6. **Credential storage differs by machine.** `nuget.config` encrypted passwords (`<Password>`) only decrypt on the same Windows machine/user that encrypted them — they will NOT work in CI or on a different dev machine. CI and any shared config must use `<ClearTextPassword>%GH_PACKAGES_PAT%</ClearTextPassword>` referencing an environment variable, never a machine-encrypted value committed to source.
7. **Auth required even for "public".** If a future maintainer flips the repo to public, GitHub Packages *still* requires an authenticated PAT to restore NuGet packages (unlike container images) — this is a known, permanent GitHub Packages limitation, not a config mistake. Don't expect "make it public" to simplify Crossbow's build.

**Why it happens:** GitHub Packages was bolted onto GitHub's existing repo-permission model rather than given first-class independent package-registry auth; NuGet's classic 401 assumptions (unauthenticated public feeds exist) don't hold here.

**How to avoid:**
- Standardize on one classic PAT scoped to `read:packages` (and `write:packages` for the publishing identity/CI-only token — keep publish and consume tokens separate) minted specifically for this purpose, not a personal all-purpose token.
- Author's own dev machine: store the PAT via `dotnet nuget add source https://nuget.pkg.github.com/jbailey2900/index.json --name github-dbftools --username jbailey2900 --password <PAT> --store-password-in-clear-text` only if on a single-user machine; otherwise accept the OS-encrypted default and re-run once per machine.
- Crossbow's CI (once it exists): create the PAT as a GitHub Actions **secret** (e.g. `DBFTOOLS_PACKAGES_PAT`), inject via `nuget.config` referencing `%DBFTOOLS_PACKAGES_PAT%`, generate the file (or `dotnet nuget add source`) as a workflow step rather than committing a config with the raw token.
- DbfTools' own publish workflow: use `GITHUB_TOKEN` with `permissions: packages: write` (same-repo case — this one *does* work, since publishing happens in DbfTools' own repo).
- Verify with `curl -u jbailey2900:<PAT> https://nuget.pkg.github.com/jbailey2900/index.json` before ever touching MSBuild/NuGet — isolates "is the token even valid" from "is nuget.config wrong."

**Warning signs:**
- `dotnet restore` fails with 401 on a fresh clone/CI runner but works on the author's existing machine (classic sign of a machine-encrypted credential or a token that was never actually configured in CI).
- `nuget.config` committed to the repo with a token embedded directly instead of an env var placeholder — a secret-scanning/security smell as well as a portability bug.
- The PAT was created as "fine-grained" (check token settings page) — swap for classic.

**Phase to address:**
Dedicated phase (or the first task of the publishing phase): "prove private-feed restore works end-to-end" using two throwaway test consumers — one simulating a fresh dev machine, one simulating CI (even if CI doesn't exist yet, a local `docker run` with a clean NuGet cache approximates it). Do this *before* wiring Crossbow's real project, so failures are isolated to the packaging mechanism, not conflated with Crossbow-specific project issues (see Pitfall 1).

---

### Pitfall 3: `PublishTrimmed=true` on `DbfToCsv` is a live landmine for the reflection-mapping API — not yet triggered, but one call-site change away

**What goes wrong:**
`DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml` has `SelfContained=true` + `PublishTrimmed=true` (confirmed: `DbfToCsv.csproj` itself has `SelfContained=false`, but the *publish profile* overrides this — anyone running `dotnet publish -p:PublishProfile=FolderProfile` or using VS's "Publish" UI gets a trimmed, self-contained build). **Today**, `DbfToCsv/Program.cs` only calls the non-generic `DbfReader.ReadDbf(path)` → `DataTable` overload, which does **not** use `PropertyInfo.SetValue` reflection at all — so this is not *currently* silently broken. But it is exactly one refactor away from breaking: the moment any trimmed+self-contained console app (DbfToCsv after "modernization," or a future tool) calls `ReadDbf<T>(path)`, the trimmer's static reachability analysis cannot see the runtime-string-driven `typeof(T).GetProperty(field.fieldName)` call site, so property setters on the target POCO that are *only* ever invoked via reflection can be trimmed away. The result is not a clean exception — it's either a `null` `PropertyInfo` (silently skipped, per existing code's `continue`) or, if the type itself survives but its unreferenced auto-property backing is pruned, no error at all: fields simply come back unpopulated. Given the milestone explicitly stops swallowing exceptions but does *not* change the "property not found → skip" behavior, a trimming-induced property loss would look identical to a legitimate DBF-column/C#-property name mismatch — nearly undiagnosable without knowing to suspect trimming.

**Why it happens:** Trimming assumes all reachable code is discoverable through static call-graph analysis; reflection driven by data (a string read out of a DBF field descriptor at runtime) breaks that assumption by design, and nothing in the current codebase has `[DynamicallyAccessedMembers]` annotations or `TrimmerRootAssembly` entries to compensate.

**How to avoid:**
- Treat `PublishTrimmed` as **incompatible** with `ReadDbf<T>()` until proven otherwise. Either:
  a) Remove `PublishTrimmed`/keep it `false` for any project that calls `ReadDbf<T>()` (simplest, recommended — DbfToCsv doesn't need trimming; it's a small internal tool), or
  b) If trimming is genuinely wanted, root the model assembly (`<TrimmerRootAssembly Include="YourModels" />`) or annotate the generic method with `[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]` on `T` in `ReadDbf<T>` — this at least gets trim *warnings* instead of *silent* failures at publish time, which is the real safety net (`PublishTrimmed` builds show `IL2075`-class warnings on the console when reflection targets aren't annotated — treat any of those warnings on `DbfTools` code as build failures, not noise).
  c) Do not extend `DbfToCsv` in the "modernize onto consistent TFMs" phase to start consuming `ReadDbf<T>()` for typed output without first addressing (a) or (b).
- This does **not** affect Crossbow: trimming/`PublishTrimmed` is a .NET-Core-and-later self-contained-publish feature; it doesn't exist for .NET Framework 4.8, so Crossbow's use of `ReadDbf<T>()` is unaffected regardless.
- Obfuscation removal (already decided) actually *helps* here — .NET Reactor's renaming was the same class of hazard as trimming, just applied unconditionally. Don't let trimming become "obfuscation's spiritual successor" for this codebase.

**Warning signs:**
- Any `dotnet publish` invocation that both sets `PublishTrimmed=true` (directly or via a `.pubxml`) *and* whose call graph reaches `ReadDbf<T>()`.
- Trim analysis warnings (`ILxxxx`) mentioning `GetProperty`, `SetValue`, or the `DbfTools` assembly during a `dotnet publish` run — currently these warnings may not even surface because the trimmed app (`DbfToCsv`) never calls the generic overload, so don't mistake "no warnings today" for "safe forever."
- Silent all-empty or partially-empty typed results after any change to how a console tool calls `DbfReader`.

**Phase to address:**
Flag explicitly in whichever phase modernizes `DbfToCsv`'s TFM/publish settings — add an explicit line item: "confirm `PublishTrimmed` is `false`, or add trim-safety annotations, before any change that lets DbfToCsv/other tools call `ReadDbf<T>()`." Also worth a one-line comment directly in `FolderProfile.pubxml` and/or `DbfReader.cs` documenting the hazard so it isn't reintroduced by a future "let's ship a trimmed single-file exe" idea.

---

### Pitfall 4: Deleting `DbfToolsNet` and consolidating namespaces silently breaks the reflection column mapping

**What goes wrong:** The parser maps DBF columns to C# properties **by name**, case-insensitively, via `typeof(T).GetProperty(field.fieldName, BindingFlags.IgnoreCase | ...)`. This has nothing to do with the assembly's own namespace (`DbfTools` vs `DbfToolsNet`) — the risk here is not the rename itself, but that the migration work happening *around* the rename (consolidating two copies, cleaning up `ArrayList`→`List<T>`, adding bounds checks, adding synthetic test fixtures) is exactly the kind of large diff where a well-meaning "cleanup" nudges a struct field name, a model property name, or a DBF field-name string literal in a test fixture, and the failure mode is silent (property not found → field skipped, not an exception) rather than a compile error.

**Why it happens:** Reflection-by-name mapping has no compiler-enforced link between the DBF field name and the C# property name; a rename on either side desyncs them without any static-analysis signal.

**How to avoid:**
- The synthetic byte-level fixtures already planned for this milestone are the correct fix — but only if they assert **every property's actual value**, not just `IsNotNull`/`Count > 0` (the current test's sin). Each field type (N, C, D, F, L, T) needs at least one fixture record with a known non-default value asserted by field.
- Add (even temporarily, for the duration of the refactor) the improvement already flagged in CONCERNS.md: log/collect skipped fields (`GetProperty` returned null) rather than silently `continue`-ing, at least in a debug/verbose mode, so a name-mismatch introduced during refactoring is visible in test output instead of manifesting as "field X is unexpectedly zero" weeks later in Crossbow.
- Keep the "namespace `DbfToolsNet` -> `DbfTools`" rename mechanically separate (a scripted find/replace + compile-check) from any changes to model classes, struct field names, or the DBF field-name strings in fixtures — don't do the rename and behavioral hardening in the same commit.

**Warning signs:**
- Any test that only checks `Count > 0` / `IsNotNull` passes even when every property mapping is broken.
- A diff touching both `Structs/FieldDescriptor.cs` (or model classes) and `DbfReader.cs` reflection logic in the same commit as the namespace consolidation.

**Phase to address:**
The "prove parser correctness with synthetic byte-level fixtures" phase must land *before or alongside* the consolidation/rename phase, not after — fixtures are the regression net for the rename itself, not just for later hardening work.

---

## Moderate Pitfalls

### Pitfall 5: ASCII encoding assumption silently corrupts POS data with accented/currency characters

**What goes wrong:** DBF format has a "language driver" byte in the header (dBASE codepage byte, historically offset 29) that identifies the actual codepage the strings were written in (e.g. CP850, CP1252, CP437). This library ignores it entirely and always decodes with `Encoding.ASCII`. `Encoding.ASCII` in .NET replaces any byte >= 0x80 with `?` (0x3F) — it does not throw, so there is zero signal that data was mangled. Aloha POS terminals (the actual data source per PROJECT.md) commonly use CP1252/OEM codepages for currency symbols (£, €, ¢), accented characters in customer/item names, or special glyphs used in menu items — all of which are >= 0x80 in the relevant codepages and will silently become `?`.

**Why it happens:** ASCII is a 7-bit encoding; any single-byte extended codepage (which is what DBF actually uses) has meaningful data in the 0x80-0xFF range that ASCII simply cannot represent, and `Encoding.ASCII.GetString` has no failure mode to signal this — it substitutes silently.

**How to avoid:** Out of scope for this milestone per PROJECT.md ("Encoding: ... not being revisited this milestone") — correctly so, since it's a behavior change with real blast radius (any downstream code doing string comparisons on currently-mangled values would see different values after a fix). Still worth doing cheaply:
- Read the actual language-driver byte during parsing (it's already being read into the header struct) and at minimum **log a warning once per file** if it indicates a non-ASCII codepage, so silent corruption becomes at least discoverable in logs rather than invisible.
- Note the risk explicitly in the README/XML doc comments on `ReadDbf`, since a future milestone will need to fix this and should not have to rediscover it by noticing garbled currency symbols in production data.

**Phase to address:** Not a phase for this milestone (explicitly deferred) — but add a one-line `PITFALLS`-sourced comment/TODO in code and carry the item into the next milestone's backlog so it isn't lost.

---

### Pitfall 6: Removing exception swallowing in `ReadDbf<T>()` turns a "quiet empty list" into an unhandled crash for Crossbow

**What goes wrong:** Today `ReadDbf<T>()` catches everything, prints to `Console.WriteLine`, and returns an empty `List<T>`. Crossbow (and any other consumer) has presumably never had to handle an exception from this call — it just gets an empty list on any failure (bad file, permission error, malformed record) and likely proceeds as if "no records today," which itself may already be silently wrong behavior in production (indistinguishable from a legitimately empty POS table). Once exceptions propagate, the very first malformed/locked/in-use Aloha table (e.g., POS software still has the file open, a truncated nightly export, a network share hiccup) throws and, if Crossbow has no try/catch around its `ReadDbf<T>()` call sites, crashes the console app outright — a regression in *availability* even though it's a correctness improvement.

**Why it happens:** Consumer code written against a "never throws" contract has no exception handling around the call, because it never needed any.

**How to avoid:**
- Audit every Crossbow call site of `DbfReader.ReadDbf<T>()` / `ReadDbf()` as part of the lockstep update (PROJECT.md already requires Crossbow to move in lockstep for the namespace change — bundle this audit into that same work) and add explicit try/catch with meaningful logging/exit-code behavior, rather than assuming "it'll just work differently now."
- Consider (if not already decided) whether the new contract should be exceptions-always, or whether specific well-understood conditions (e.g., file genuinely has zero records) should remain non-throwing while genuine errors (corrupt header, I/O failure) throw — the goal is "caller can tell success-with-no-data from failure," which doesn't strictly require every code path to throw.
- Document the new contract (what throws, what doesn't) in XML doc comments on the public API — this is now a "breaking change consumers must handle" and deserves the same visibility as a SemVer major bump communicates.

**Warning signs:** Crossbow's own error handling/logging around DBF reads consists only of checking `.Count` or iterating an empty collection with no surrounding try/catch.

**Phase to address:** The phase that changes exception behavior in DbfTools must include (or be immediately followed by, before release) the corresponding Crossbow-side update — do not ship v1.0.0 with this breaking change until Crossbow's call sites have been updated to handle it, since PROJECT.md's Core Value is explicitly about Crossbow continuing to work.

---

### Pitfall 7: Deleting `DbfToolsNet` from the `.sln` seems trivial, but a rushed removal drags stale references

**What goes wrong:** This one is genuinely low-complexity here (verified: `DbfToolsNet` is only referenced by `DbfTools.sln` itself — no other project has a `ProjectReference` to it, and the two `.nrproj` Reactor files aren't wired into the `.sln` or any build target at all, so there's no MSBuild target to update). The realistic failure modes are: leaving a dangling `Project(...)` GUID entry in the `.sln` after deleting the folder (VS silently tolerates this but `dotnet sln list`/CI tooling may not), forgetting to `git rm` the `.nrproj` files (they're orphaned but still tracked), and leftover `bin`/`obj` folders under the deleted directory that get picked up by a stray `**/*.csproj` glob in some future automation.

**Why it happens:** `.sln` files are hand-edited XML-ish text with GUIDs; removing a project via the file system without also running `dotnet sln remove` (or the VS "Remove" command, which does clean up the .sln) leaves stale entries.

**How to avoid:**
- Use `dotnet sln DbfTools.sln remove DbfToolsNet/DbfToolsNet.csproj` (or VS Solution Explorer "Remove") rather than manually deleting the directory and hand-editing the `.sln`.
- Explicitly `git rm DbfTools.nrproj DbfToolsNet/DbfToolsNet.nrproj` — since they're not referenced by any build target, nothing will complain if they're merely deleted from disk but not from git tracking, but they're clutter and, worse, a future contributor might assume they're still load-bearing.
- After removal, do a clean `git clone` to a scratch directory and confirm `dotnet build DbfTools.sln` succeeds with zero warnings about missing projects — cheap and catches any stale `.sln` entries immediately.

**Warning signs:** `dotnet sln list` still shows `DbfToolsNet` after the directory is deleted; `git status` shows `.nrproj` files as still tracked after the "obfuscation removed" commit.

**Phase to address:** The consolidation phase itself — this is a same-phase cleanup step, not a separate concern, but call it out explicitly in that phase's plan/checklist so it isn't skipped in the rush to get the netstandard2.0 build passing.

---

## Minor Pitfalls

### Pitfall 8: GitHub Packages NuGet package/owner name is force-lowercased — cosmetic but trips up copy-pasted URLs and casing-sensitive scripts

**What goes wrong:** GitHub Packages' NuGet API converts package identifiers to lowercase on the server/client boundary. If the `PackageId` in the `.csproj` is `DbfTools` (mixed case, matching the desired namespace) and the GitHub owner is `jbailey2900`, the source URL and any manually-typed references should use the exact casing GitHub expects for the *owner* segment (`https://nuget.pkg.github.com/jbailey2900/index.json` — owner segment case usually doesn't matter much in practice since GitHub usernames are effectively case-insensitive already), but package-id casing mismatches between what's requested and what's actually indexed can cause "package not found"-style restore failures that look like an auth problem but are actually a casing/typo problem.

**Why it happens:** NuGet package IDs are conventionally treated case-insensitively package-name-wise, but some registries (including GitHub Packages) normalize more aggressively than others, and copy-pasted example URLs/commands from blog posts often have inconsistent casing that doesn't match this specific repo/owner.

**How to avoid:** Keep `PackageId` exactly `DbfTools` (already decided) and always generate the `nuget.config`/source-add commands programmatically (script or documented exact command) rather than hand-typing owner/package casing from memory each time a new machine or CI runner is set up.

**Phase to address:** Covered by the same "prove private-feed restore works end-to-end" phase as Pitfall 2 — no separate phase needed, just don't hand-type URLs from memory.

---

### Pitfall 9: SemVer discipline slips once "just ship v1.0.0" pressure hits, and immutability makes the mistake permanent

**What goes wrong:** GitHub Packages enforces version immutability: once `v1.0.0` is pushed, that exact version can never be re-pushed with different content, even after deletion (private packages can be deleted with no download-count threshold, and deletion allows a 30-day recovery window, but the version number itself becomes unusable for a fresh push — it stays "reserved"). If `v1.0.0` is tagged and published before the parser-correctness fixtures/bounds-checking work is actually verified working, the fix requires a new version (`v1.0.1`), which is a minor speed bump — but if the *tag-triggered* CI pushes before the author notices a mistake (e.g., tags `v1.0.0` on the wrong commit, or a test gap slips through), there's no "take it back."

**Why it happens:** Tag-triggered release automation removes the manual "are you sure" gate that made accidental releases rare when publishing was a deliberate CLI action.

**How to avoid:**
- Use prerelease tags (`v1.0.0-rc1`, `v1.0.0-rc2`, ...) for the tag-triggered pipeline's own validation runs while stabilizing, and only tag the bare `v1.0.0` once a release candidate has actually been consumed successfully by Crossbow in a real test.
- Make the CI workflow require the full test suite (including the new synthetic fixtures) to pass as a hard gate before `dotnet nuget push`, not just before `dotnet pack` — a green pack with a failing test suite must not be publishable.
- Treat the first real `v1.0.0` push as the point of no return and treat any pre-1.0 mistakes as free (use `v0.x.y` or prerelease suffixes until Crossbow has actually validated the package in anger).

**Phase to address:** The CI/publishing phase's workflow definition — gate `nuget push` behind test success, and use prerelease tags for at least one full dry-run before the real `v1.0.0`.

---

## Technical Debt Patterns

| Shortcut | Immediate Benefit | Long-term Cost | When Acceptable |
|----------|-------------------|-----------------|------------------|
| Ship v1.0.0 without fixing the "property not found -> silent skip" reflection path | Faster release | A future refactor/rename anywhere in the pipeline (DBF field name, C# property name) fails silently again, exactly as it does today | Never for this milestone — the whole point is hardening; at minimum log skipped fields |
| Leave `PublishTrimmed=true` in `FolderProfile.pubxml` since DbfToCsv "doesn't hit that path today" | No immediate work | One future call-site change (e.g., typed CSV output) silently breaks with no compile-time or even publish-time signal if nobody remembers this file exists | Only acceptable if the pubxml is deleted or the risk is documented directly in the file/csproj |
| Use `GITHUB_TOKEN` everywhere instead of setting up a dedicated PAT | Simpler workflow YAML | Breaks the moment Crossbow's CI (different repo) needs to restore — will need to be redone anyway | Acceptable only for DbfTools' own same-repo publish step, never for Crossbow's restore |
| Encode PAT with default (OS-encrypted) `nuget.config` password on the dev machine | Zero extra effort | Doesn't transfer to CI or a second dev machine; "works on my machine" for auth | Acceptable only until CI exists — must be revisited before Crossbow gets a CI pipeline |

## Integration Gotchas

| Integration | Common Mistake | Correct Approach |
|-------------|----------------|-------------------|
| GitHub Packages (NuGet, restore) | Assuming `GITHUB_TOKEN` works cross-repo | Classic PAT with `read:packages`, stored as a secret, referenced via env var in `nuget.config` |
| GitHub Packages (NuGet, publish) | Using a fine-grained PAT | Use a classic PAT (fine-grained tokens don't support NuGet operations yet); for same-repo CI publish, `GITHUB_TOKEN` with `packages: write` permission works |
| GitHub Packages (versioning) | Trying to fix a bad release by re-pushing the same version | Bump the version; treat pre-1.0 mistakes as free via prerelease tags |
| netstandard2.0 -> net48 consumer | Assuming "it built" means "it runs" | Always smoke-test the actual `ReadDbf` call path on a genuinely clean machine/container after restore, not just `dotnet build` |

## Performance Traps

Not the focus of this research pass (existing `CONCERNS.md` already documents the DataTable-in-memory and reflection-per-field-per-record patterns as known, accepted debt for this milestone's scope). No new performance traps introduced specifically by the netstandard2.0/GitHub Packages migration itself — marshaling and reflection cost is unchanged by target framework.

## Security Mistakes

| Mistake | Risk | Prevention |
|---------|------|------------|
| Committing a PAT (even scoped to `read:packages`) directly into a `nuget.config` in git history | Anyone with repo read access can pull/push packages as that identity; git history is "effectively permanent" per PROJECT.md's own stated constraint | Reference the PAT via environment variable placeholder in the committed `nuget.config`; keep the actual token only in local machine config / CI secrets |
| Reusing one PAT for both publish (`write:packages`) and every consumer's restore | A leak on any consuming machine grants publish rights to the feed | Mint a `read:packages`-only PAT for consumers (Crossbow CI, dev machines); keep a separate `write:packages` token used only by DbfTools' own release workflow |

## "Looks Done But Isn't" Checklist

- [ ] **netstandard2.0 package builds and packs successfully:** Often missing proof that the *consumer* can actually restore and run it — verify on a genuinely clean machine/container, not just `dotnet build` on the author's dev box where old package caches/DLLs may mask the real behavior.
- [ ] **Private feed restore works for the author:** Often missing verification that it also works for CI / a second machine — the encrypted-credential trap (Pitfall 2) makes "works for me" misleading.
- [ ] **Reflection mapping tests pass:** Often missing per-field-value assertions — verify the fixtures actually check values, not just `Count > 0`/`IsNotNull` (the exact gap in the current single test).
- [ ] **`v1.0.0` tagged and published:** Often missing a dry run via prerelease tag first — verify the full pipeline (build, test, pack, push, and an actual Crossbow-side restore) has been exercised at least once before the irreversible bare `v1.0.0` push.
- [ ] **Exception-propagation change "done":** Often missing the corresponding consumer-side (Crossbow) try/catch update — verify Crossbow's call sites were audited and updated in the same window, not left assuming the old "never throws" contract.

## Recovery Strategies

| Pitfall | Recovery Cost | Recovery Steps |
|---------|---------------|-----------------|
| Botched `v1.0.0` push (bad content, wrong commit) | LOW-MEDIUM | Cannot reuse the version number. Delete the bad version (private package, no download threshold) if desired for tidiness, then push `v1.0.1` with the fix; update Crossbow's `PackageReference` version. |
| Crossbow can't restore due to auth (discovered post-migration) | LOW | Re-verify PAT scope/type (classic, `read:packages`), regenerate `nuget.config` with env-var-based credential, re-test with `curl -u` before touching MSBuild again. |
| Reflection mapping silently broke after a rename (caught late, e.g. in production) | MEDIUM | Diff the DBF field names (from a real/sample file) against the model's property names field-by-field; add the missing fixture case that would have caught it; consider adding a startup-time "unmapped field" warning log as a permanent safety net. |
| `PublishTrimmed` silently dropped fields in a future trimmed console tool | MEDIUM | Disable `PublishTrimmed` for that project as an immediate fix; if trimming is truly wanted, add `[DynamicallyAccessedMembers]` annotations and re-verify with a full trim-warnings-as-errors build. |

## Pitfall-to-Phase Mapping

| Pitfall | Prevention Phase | Verification |
|---------|------------------|---------------|
| Crossbow's packages.config/non-SDK project can't restore netstandard2.0 cleanly (P1) | Crossbow integration phase (first gate, before any DbfTools behavior work is called "done") | Fresh clone/clean machine restore + actually running Crossbow's `ReadDbf` call path, not just a successful build |
| Private GitHub Packages auth failures (P2) | Dedicated "prove private feed restore works" phase, before wiring the real Crossbow project | `curl -u` auth check + `dotnet restore` from a throwaway consumer project simulating both a dev machine and CI |
| `PublishTrimmed` + reflection conflict on DbfToCsv (P3) | DbfToCsv modernization phase | Explicit checklist item: confirm `PublishTrimmed=false` (or trim-safety annotations added) before any change lets DbfToCsv call `ReadDbf<T>()` |
| Reflection mapping silently breaks during consolidation/rename (P4) | Synthetic byte-level fixtures phase, landed before/alongside the consolidation-and-rename phase | Fixtures assert per-field values for every DBF type (N, C, D, F, L, T), not just count/non-null |
| ASCII encoding silently corrupts non-ASCII POS data (P5) | Out of scope this milestone; carry forward as backlog item | N/A this milestone — add a TODO/log-once warning as a cheap interim mitigation |
| Removing exception swallowing breaks Crossbow's untested error paths (P6) | Same phase that removes the swallow-and-return-empty-list behavior | Crossbow call sites audited and updated with try/catch in the same window, before `v1.0.0` ships |
| Deleting `DbfToolsNet`/.nrproj leaves stale `.sln`/git entries (P7) | Consolidation phase (same-phase checklist item) | Clean clone + `dotnet build DbfTools.sln` with zero missing-project warnings; `git status` shows no orphaned `.nrproj` tracked files |
| GitHub Packages lowercase package-id quirk (P8) | Same "prove private feed restore" phase as P2 | Source-add commands scripted/documented exactly, not hand-typed from memory |
| SemVer/immutability mistakes on first real release (P9) | CI/publishing workflow phase | `nuget push` gated behind full test success; at least one prerelease-tag dry run exercised before the bare `v1.0.0` tag |

## Sources

- [dotnet/standard#481 — Issues with .NET Standard 2.0 with .NET Framework & NuGet](https://github.com/dotnet/standard/issues/481)
- [dotnet/docs#46894 — System.Net.Http assembly binding redirect behavior: net framework 4.x with netstandard2.0 dependency](https://github.com/dotnet/docs/issues/46894)
- [dotnet/runtime#109851 — same topic](https://github.com/dotnet/runtime/issues/109851)
- [Nick Craver — Binding Redirects](https://nickcraver.com/blog/2020/02/11/binding-redirects/)
- [Resolving "Could not load file or assembly 'netstandard, Version=2.0.0.0'" — codestudy.net](https://www.codestudy.net/blog/could-not-load-file-or-assembly-netstandard-version-2-0-0-0-reference-assemblies-should-not-be-loaded-for-execution/)
- [Microsoft Learn — Redirecting Assembly Versions (.NET Framework)](https://learn.microsoft.com/en-us/dotnet/framework/configure-apps/redirect-assembly-versions)
- [GitHub Docs — Working with the NuGet registry](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry)
- [GitHub Docs — About permissions for GitHub Packages](https://docs.github.com/en/packages/learn-github-packages/about-permissions-for-github-packages)
- [GitHub Docs — Deleting and restoring a package](https://docs.github.com/en/packages/learn-github-packages/deleting-and-restoring-a-package)
- [NuGet/Home Wiki — Package Immutability](https://github.com/NuGet/Home/wiki/Package-Immutability)
- [GitHub community discussion #67032 — 401 on CI restore](https://github.com/orgs/community/discussions/67032)
- [GitHub community discussion #26974 — 401/403 on dotnet restore](https://github.com/orgs/community/discussions/26974)
- [GitHub community discussion #178425 — Unauthorized downloading org package via nuget](https://github.com/orgs/community/discussions/178425)
- [GitHub community discussion #166524 — how to push nuget package to github packages](https://github.com/orgs/community/discussions/166524)
- [GitHub community discussion #25282 — how to authenticate to install from GitHub Packages](https://github.com/orgs/community/discussions/25282)
- [Damir's Corner — GitHub NuGet registry isn't public](https://www.damirscorner.com/blog/posts/20241025-GitHubNuGetRegistryIsNotPublic.html)
- [NuGet/Home#2522 — case-insensitive package id/version comparison](https://github.com/NuGet/Home/issues/2522)
- [NuGet/Home#2901 — Restore is case sensitive in weird ways](https://github.com/NuGet/Home/issues/2901)
- [Microsoft Learn — nuget.config file reference (ClearTextPassword / env vars)](https://learn.microsoft.com/en-us/nuget/reference/nuget-config-file)
- [Mohamad Dbouk — Fix NuGet 401 Unauthorized on a Private Azure DevOps Feed (credential-encryption cross-machine issue, same root cause pattern applies to GitHub Packages)](https://mdbouk.com/how-to-resolve-unauthorized-access-issue-with-private-nuget-repository/)
- [Microsoft Learn — Marshal.PtrToStructure Method](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.marshal.ptrtostructure)
- [dotnet/runtime#13756 — Marshal.PtrToStructure<T> does not permit constructed generics](https://github.com/dotnet/runtime/issues/13756)
- [Microsoft Learn — Prepare .NET libraries for trimming](https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/prepare-libraries-for-trimming)
- [Microsoft Learn — Fixing trim warnings](https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/fixing-warnings)
- [Microsoft Learn — Understanding trim analysis](https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/trimming-concepts)
- [AnswerOverflow — Property setter disappears on PublishTrimmed](https://www.answeroverflow.com/m/1350743903069802580)
- [devleader.ca — Making Reflection Native AOT Safe in .NET 10: DynamicallyAccessedMembers Guide](https://www.devleader.ca/2026/05/28/making-reflection-native-aot-safe-in-net-10-dynamicallyaccessedmembers-guide)
- Repo inspection (this session): `DbfToCsv.csproj`, `DbfToCsv/Properties/PublishProfiles/FolderProfile.pubxml`, `DbfToCsv/Program.cs`, `DbfTools.sln`, `DbfTools/DbfReader.cs`, `DbfToolsNet/DbfReader.cs` — confirmed current call-site behavior, publish-profile settings, and `.sln`/project reference graph directly rather than assuming from documentation alone.

**Open item requiring verification (could not be resolved from this repo alone):** Crossbow's actual `.csproj` format (SDK-style vs. legacy, PackageReference vs. packages.config) was not available to inspect in this session — Pitfall 1's severity depends entirely on this fact and should be the very first thing checked when work on the Crossbow-integration phase begins.

---
*Pitfalls research for: netstandard2.0 retargeting, private GitHub Packages, .NET Framework 4.8 consumption*
*Researched: 2026-07-13*
