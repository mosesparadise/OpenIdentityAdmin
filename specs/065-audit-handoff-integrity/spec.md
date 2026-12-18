# M08-A audit handoff integrity

[Approval](../../docs/approval.md) · [FR-12 and NFR-02/06/08](../../docs/approved-v0.2/00-prd.md) · [Operations](../../docs/approved-v0.2/05-verification-operations.md)

An operator needs to detect missing or changed acknowledged handoffs without republishing anything. Use one explicit journal and only its own store. Preserve files and receipts including unexpected entries. Distinguish absent source evidence, unsafe files, changes and missing files. Never report a failed read of the database as successful verification. Keep identities, paths, keys, digests, contents and provider messages out of command output. Independent tamper evidence and downstream custody are separate work.
