---
status: complete
phase: 01-characterization-test-harness
source: 01-01-SUMMARY.md, 01-02-SUMMARY.md, 01-03-SUMMARY.md, 01-04-SUMMARY.md, 01-05-SUMMARY.md, 01-06-SUMMARY.md, 01-07-SUMMARY.md, 01-08-SUMMARY.md
started: 2026-07-13T00:00:00Z
updated: 2026-07-13T00:00:00Z
---

## Current Test

[testing complete]

Confirmed by user 2026-07-13. The consumer-visible Defect B behavior change and the five
deliberately-pinned known defects were both surfaced at the checkpoint and accepted.

## Tests

<!-- All entries below are auto-covered per `uat classify-coverage` (mode: coverage,
     all_auto_covered: true on all 8 SUMMARYs). Independently re-verified by running
     `dotnet test --filter "TestCategory!=Integration"` → 34 passed, 0 failed. -->

### 1. DbfFileBuilder constructs valid DBF bytes, byte-identical to an independent hand-authored oracle
expected: DbfFileBuilder_MatchesKnownGoodBytes + DbfFileBuilder_EmitsExactSizedHeaderAndDescriptorSlices pass
result: pass
source: automated
coverage_id: 01-01/D1

### 2. Corruption escape hatches (OverrideHeaderLen/RecordLen/NumRecords, FlipByte, WriteToTempFile) exist and compile
expected: FlipByte_ReturnsMutatedCloneWithoutModifyingSource passes
result: pass
source: automated
coverage_id: 01-01/D2

### 3. Test project upgraded to MSTest 4.3.2 / Test.Sdk 18.7.0 / coverlet 10.0.1; sample.dbf copies to output
expected: build exits 0; sample.dbf present in bin/Debug/net8.0/
result: pass
source: automated
coverage_id: 01-01/D3

### 4. Sample.ASD (untestable Memo property) removed with documented rationale
expected: build exits 0; no `object`-typed property remains in sample.cs
result: pass
source: automated
coverage_id: 01-02/D1

### 5. DbfToolTests resolves sample.dbf via AppContext.BaseDirectory, asserts by value (not IsNotNull)
expected: TestReadDbf passes; no hardcoded d:\ path
result: pass
source: automated
coverage_id: 01-02/D2

### 6. Every field of every record asserted by exact value across N/C/D/F/L types
expected: ReadDbf_AssertsExactFieldValuesPerRecord passes
result: pass
source: automated
coverage_id: 01-03/D1

### 7. Fixture data is heterogeneous and non-sentinel (TEST-03)
expected: distinct, non-zero, non-repeating values; varying field lengths between adjacent same-type fields
result: pass
source: automated
coverage_id: 01-03/D2

### 8. One-byte corruption of the record-stride byte provably shifts subsequent records
expected: FlippingRecordStrideByte_ShiftsSubsequentRecordsAndChangesParsedOutput passes
result: pass
source: automated
coverage_id: 01-03/D3

### 9. One-byte corruption inside the record-content region provably shifts an adjacent field
expected: FlippingFieldLengthDescriptorByte_ShiftsAdjacentFieldAndChangesParsedOutput passes
result: pass
source: automated
coverage_id: 01-03/D4

### 10. Deleted records (0x2A) excluded from all three readers, proven per-field/per-cell
expected: three DeletedRecordTests pass (generic, DataTable, min/max probe)
result: pass
source: automated
coverage_id: 01-04/D1

### 11. DataTable inferred column types and per-cell values asserted by value; Trim divergence and DBNull pinned
expected: three DataTableReaderTests pass
result: pass
source: automated
coverage_id: 01-04/D2

### 12. DbfFieldReader's ArrayList<FieldDescriptor> return pinned by exact value (safe for Phase 2 API-01 swap)
expected: ReadDbf_ReturnsFieldDescriptorsByValue passes
result: pass
source: automated
coverage_id: 01-05/D1

### 13. Min/MaxValues asserted against hand-computed values; decimal 'N' field proven absent
expected: two DbfFieldReaderTests pass
result: pass
source: automated
coverage_id: 01-05/D2

### 14. Empty table: generic returns empty list; DataTable has zero rows but preserves columns and types
expected: two EdgeCaseTests pass
result: pass
source: automated
coverage_id: 01-05/D3

### 15. Boundary numerics: max-fit and negative parse; overflow silently truncates the read (defect pinned)
expected: BoundaryNumerics_MaxFitAndNegativeParseCorrectly_OverflowSilentlyTruncatesTheRead passes
result: pass
source: automated
coverage_id: 01-05/D4

### 16. Empty/padded string fields: generic trims, DataTable path keeps spaces untrimmed
expected: two EdgeCaseTests pass, pinning the divergence in both directions
result: pass
source: automated
coverage_id: 01-05/D5

### 17. Invalid date '00000000': generic leaves DateTime.MinValue; DataTable leaves DBNull.Value
expected: two EdgeCaseTests pass
result: pass
source: automated
coverage_id: 01-05/D6

### 18. Missing file path returns empty (not-thrown) results from all three readers
expected: MissingFile_AllThreeReaders_ReturnEmptyResultsWithoutThrowing passes
result: pass
source: automated
coverage_id: 01-05/D7

### 19. Integration tests excluded from CI at DISCOVERY time by category filter, not at runtime (TEST-10)
expected: --filter "TestCategory!=Integration" attempts 0 Integration tests; --filter "TestCategory=Integration" finds exactly 2
result: pass
source: automated
coverage_id: 01-06/D1

### 20. Real Aloha path comes only from DBFTOOLS_ALOHA_PATH env var — no file for git to pick up (TEST-11)
expected: IntegrationTests.GetAlohaPath reads the env var; no path literal in repo
result: pass
source: automated
coverage_id: 01-06/D2

### 21. .gitignore refuses *.dbf/*.dbt/*.cdx/*.fpt/*.idx; exactly one synthetic fixture tracked (PII guard)
expected: git ls-files returns exactly DbfToolsTests/sample.dbf; no POS data tracked
result: pass
source: automated
coverage_id: 01-06/D3

### 22. Defect A pinned: 'T' field consumed zero bytes, misaligning subsequent fields (pre-fix characterization)
expected: DefectA_TimestampFieldConsumesZeroBytes_MisalignsSubsequentCodeField passes, contrasted against correct DataTable handling
result: pass
source: automated
coverage_id: 01-07/D1

### 23. Defect B pinned: unmapped column's `continue` desynced the cursor; magnitude tracks fieldLen
expected: two DefectB pin tests pass (equal-length and different-length orphan columns)
result: pass
source: automated
coverage_id: 01-07/D2

### 24. DtDbfReader's non-exhaustive 'N' inference pinned as a crash, exception type determined empirically
expected: Pin3_DtDbfReader_NonExhaustiveNInference_ThrowsWhenFirstRecordContainsUnexpectedDot passes
result: pass
source: automated
coverage_id: 01-07/D3

### 25. Residue pinned: mapped property with unsupported type byte ('M') still consumes zero bytes
expected: Pin4_MappedPropertyWithUnsupportedTypeByte_ConsumesZeroBytes_MisalignsSubsequentField passes
result: pass
source: automated
coverage_id: 01-07/D4

### 26. KnownDefects category exists; full non-Integration harness green at 33 tests
expected: 33 passed, 0 failed
result: pass
source: automated
coverage_id: 01-07/D5

### 27. Defect A FIXED: case 'T' reads 8 bytes; subsequent field no longer misaligned
expected: DefectA_Fixed_TimestampFieldParsesCorrectly_CodeFieldNoLongerMisaligned passes
result: pass
source: automated
coverage_id: 01-08/D1

### 28. Defect B FIXED: unmapped-column guard now reads and discards its bytes; cursor stays in sync
expected: two DefectB_Fixed tests + ReadDbf_ToleratesUnmappedColumn_DeclaredPropertiesStillReadCorrectly pass
result: pass
source: automated
coverage_id: 01-08/D2

### 29. ROADMAP success criterion #1 satisfied: byte-by-byte builder drives full-type by-value coverage
expected: ReadDbf_AssertsExactFieldValuesPerRecord passes across all types
result: pass
source: automated
coverage_id: 01-08/D3

### 30. Full non-Integration harness green at 34 tests; Structs/ untouched (Pack = 1 layouts intact)
expected: 34 passed, 0 failed; `git diff --exit-code DbfTools/Structs/` exits 0
result: pass
source: automated
coverage_id: 01-08/D4

## Summary

total: 30
passed: 30
issues: 0
pending: 0
skipped: 0
blocked: 0

## Gaps

[none]

## Notes

**Cold-start smoke test:** not applicable. Phase 1 touched no server, app entrypoint,
database, migration, seed, or container file — the changed surface is a .NET class
library and its MSTest project. No fresh-start failure mode exists to smoke.

**Independent re-verification (not just SUMMARY self-report):**
`dotnet test DbfToolsTests/DbfToolsTests.csproj --filter "TestCategory!=Integration"`
→ **34 passed, 0 failed**, run live during this UAT session. This matches 01-08's D4 claim.
