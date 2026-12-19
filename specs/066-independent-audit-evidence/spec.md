# Independent audit evidence for acknowledged handoffs

An investigator restoring a frozen journal and its private directory needs to detect coordinated changes that still pass [local verification](../../docs/operations/audit-integrity.md). A separate custodian assigns a unique snapshot ID, reviews the capture, signs it offline and retains the record, signature and inventory independently.

- FR-12, NFR-08. Produce one deterministic, bounded record per complete, nonempty journal on a stable copy. Cover ordered acknowledged receipt metadata and exact version-one file bytes. Exclude identifiers of individual events, paths, raw content and credentials from output.
- FR-12, NFR-02. Require a trusted snapshot and pinned public key for verification. Reject untrusted evidence before scanning. Detect any changed acknowledged set or projection, including simultaneous matching edits. Preserve the original journals, receipts and files.
- NFR-03, NFR-06. Limit memory, queries and elapsed effort. Abort on gaps in local evidence, unsupported capacity or failed reads. Rehearse on both providers and document custody, missed captures, key change and recovery decisions.

The unit of comparison is a frozen copy. A changing live directory cannot establish a baseline. Production signing, retention policy, custody service, continuous collection and deployment remain separate decisions. Existing API, browser, worker and database contracts stay unchanged.
