# M08-A restricted audit investigation

[Approval](../../docs/approval.md) · [Product scope](../../docs/approved-v0.2/00-prd.md) · [v1 management contract](../../docs/approved-v0.2/04-data-api-contracts.md)

An operator holding the current audit.read grant can investigate recent platform security events through the browser and v1 API, filter by UTC interval, action, outcome and safe actor or target identifiers and traverse simultaneous events without omissions. Recheck every request. Show finite actions and safe references, never raw selectors, credentials, session handles or payloads. Prevent a stale result surviving denial or expiry. Test both supported providers. Keep separate session delivery records, exports, retention and external delivery outside this read-only change.
