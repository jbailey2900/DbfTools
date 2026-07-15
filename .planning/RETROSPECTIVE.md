# Project Retrospective

*A living document updated after each milestone. Lessons feed forward into future planning.*

## Milestone: v1.0.0 — Hardening & Packaging

**Shipped:** 2026-07-15
**Phases:** 7 | **Plans:** 37 | **Tasks:** 85

### What Was Built
- A byte-level regression oracle from zero: `DbfFileBuilder` + by-value fixtures for every field
  type (N, C, D, F, L, T), the DataTable path, deleted-record skipping, and edge cases — which
  immediately caught and fixed two real data-corruption defects (Defect A: `'T'` zero-byte read;
  Defect B: unmapped-column cursor desync).
- An honest public API contract: `DbfFormatException` (reason + byte offset), bounds-checked reads,
  propagating (never swallowed) errors, `ArrayList`→`List<FieldDescriptor>`, zero nullable warnings,
  full XML docs, and `CommandLineParser` shed from the library (zero package dependencies).
- A proven `netstandard2.0` retarget: a real net48 desktop-CLR test host executes by-value parse
  assertions against the library as a blocking CI gate — then `DbfToolsNet` and both `.NET Reactor`
  obfuscation projects were deleted on that authority.
- A mistake-proof packaging boundary: exactly one packable project, Central Package Management, and a
  fail-closed `BanPublishTrimmed`/`PublishAot` guard defusing the reflection-mapping trim landmine.
- A correct, MIT-licensed, SourceLinked `.nupkg` with tag-driven MinVer versioning, published to the
  private GitHub Packages feed and proven restored + executed from a clean net48 consumer.
- `v1.0.0` shipped after a full `v1.0.0-rc1` dry run of the immutable release pipeline, with a
  238-line `MIGRATION.md` for the Crossbow cutover.

### What Worked
- **Tests-first as a hard gate.** Building the regression oracle before any breaking change paid for
  itself immediately — it found Defects A and B and proved the fixes consumed exactly the right byte
  count. Refactoring a byte-level binary parser blind was never on the table.
- **RED-first CI guards.** Every guard (obfuscation recurrence, pack-count, trim-ban, CPM, PackSmoke,
  the CI→publish gate) was proven to actually fail against the real violating state *before* being
  trusted green — no vacuous guards shipped.
- **"Compiling is not proof."** Requiring a net48 process to *execute* against the library, not just
  compile, is what made the netstandard2.0 retarget trustworthy enough to delete the fallback.
- **Immutability discipline.** A `v1.0.0-rc1` dry run exercised the whole pipeline before the
  irreversible `v1.0.0` tag — the right posture for a feed where versions can never be re-pushed.
- **Pinning known defects as passing tests** turned each fix into a visible, deliberate test edit
  rather than a silent behavior drift.

### What Was Inefficient
- **Nyquist validation lagged verification.** Four phases (3 missing, 4/5/7 draft) carry no
  authoritative `VALIDATION.md` verdict at ship time — a process artifact, not a product gap, but it
  means the paper trail trails the actual (passing) verification.
- **SUMMARY frontmatter completeness slipped.** Five requirements closed by later-phase plans were
  never written into their plan `requirements-completed` frontmatter; all are verified satisfied
  elsewhere, but the traceability had to be reconstructed at audit time.
- **Doc drift in `.claude/CLAUDE.md`** — a Phase 4 commit claimed dependency-version fixes only
  partially applied. Cosmetic, but it's the kind of thing that erodes trust in the docs.

### Patterns Established
- **Default-deny build invariants** (`IsPackable=false`, `BanPublishTrimmed`) enforced repo-wide with
  a single project opting in — defends against *the next project someone adds*, not just today's.
- **Detection vs. containment as two distinct controls** — `ci.yml` packs the solution and asserts
  one `.nupkg` falls out (detection); `release.yml` packs by explicit project path (containment).
  Neither substitutes for the other.
- **Self-testing CI guards** that assert their own regex still matches a known-violating sentinel, so
  a typo can't silently turn a guard into a no-op.
- **Escape-hatch commit bodies** — the DbfToolsNet deletion commit records the exact restore path
  (binary md5, sibling-repo copies) and an explicit DO-NOT-RESTORE rationale.

### Key Lessons
1. For a reflection-by-name parser, symbol-renaming hazards (obfuscation, trimming, AOT) are the
   dominant silent-failure class — treat them as hard build errors, not warnings, and prove the ban
   fail-closed in CI.
2. "Verified" (VERIFICATION.md passed) and "validated" (Nyquist VALIDATION.md) are different gates;
   letting validation lag creates audit friction at milestone close even when the product is sound.
3. Culture-invariant parsing and byte-exact fixtures catch bugs the "green on my machine" suite never
   will — the de-DE decimal-separator corruption was found by review, not by the passing tests.
4. Immutable artifact feeds demand a dry-run tag before the real one; bake that into the release
   sequence rather than treating it as optional caution.

### Cost Observations
- Model mix: predominantly Opus for planning/execution (adaptive profile); not separately metered.
- Sessions: multi-session across 2026-07-13 → 2026-07-15 (3 calendar days).
- Notable: 166 files changed (+31,073 / −1,462) for a milestone that shipped ~1,600 LOC of product
  code — the bulk is tests, CI, fixtures, and planning artifacts, which is the expected shape for a
  hardening milestone whose deliverable is *trust*, not features.

---

## Cross-Milestone Trends

### Process Evolution

| Milestone | Phases | Plans | Key Change |
|-----------|--------|-------|------------|
| v1.0.0 | 7 | 37 | First milestone. Established tests-first hard gates, RED-first CI guards, and the netstandard2.0 packaging pipeline. |

### Cumulative Quality

| Milestone | Tests (net48 / modern) | Package Deps | Guards |
|-----------|------------------------|--------------|--------|
| v1.0.0 | 69 net48 / 75 net10.0 | 0 (library) | 7+ CI invariants |

### Top Lessons (Verified Across Milestones)

1. (First milestone — cross-milestone verification pending v1.1+.)
