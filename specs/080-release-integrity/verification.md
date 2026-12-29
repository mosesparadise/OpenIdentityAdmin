# M09-E verification

[Tasks](tasks.md) · [Reproduction](quickstart.md) · [Approved scope](spec.md)

Record engineering checks, failure cases, observed scope and outstanding owner decisions separately. Preserve private artifacts in restricted storage.

- T001 · FR-18/25, NFR-01/08/14. Reviewed [managed component evidence](quickstart.md#managed-release-inventory), graph edges, original archive entries, output permissions and failure handling. All 72 local checks passed including 17 inventory controls. Reconciled the retained M09-B build at `8971f0d97` against its original publication digest. The five graphs declared 77 distinct NuGet packages and accounted for 426 binary paths across the five host directories. The locked content and restored archive digests differ for 75 packages. Both are checked separately. The current build is verified through the full CI publication job.

- T002 · FR-18/25, NFR-01/08/14. Reviewed [frontend scope](quickstart.md#browser-and-generator-dependencies) and tightened conflicting package identities, exact pins, aliases, generator overrides, notice coverage and external input checks. Passed 86 local release and supply-chain tests including 14 JavaScript inventory cases, 207 UI tests and both npm checks with Node 24.19.0 and npm 11.9.0. The 104 UI and 76 generator paths include 13 script inputs from six packages and one CSS package. Six bundled ranges in the optional WASI tool remain ranges. All seven generated assets were unchanged. An isolated build rejected an outside dependency tree and then a stale source list. T001 passed all 155 CI jobs in [#354](https://github.com/mosesparadise/OpenIdentityAdmin/pull/354).
