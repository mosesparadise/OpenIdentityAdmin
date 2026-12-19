# Rehearse downstream audit forwarding

This exercise answers a recovery question. If a collector loses the reply to a write, how can it establish whether the receiver kept the correct bytes? Use an authenticated receipt lookup before attempting another write. A completed [local handoff](audit-delivery.md) alone establishes only local delivery.

## Run the drill

Use a Linux development checkout with the pinned .NET SDK, restored dependencies, Docker and the approved disposable PostgreSQL 18 and SQL Server 2022 images. Run the following from the repository root.

```sh
dotnet test --project tests/persistence/IdentityPlatform.Persistence.Tests \
  --parallel none --filter-class '*AuditForwardingTests'
```

Expect four passing cases with no skips. The fixtures supply synthetic journals, two private storage locations, ephemeral TLS credentials and a loopback Kestrel receiver. The test destroys its copies at teardown. It uses no external collector, deployment secrets or production records. No service, scheduler, endpoint setting or migration enables this protocol in a deployed host.

## Trust boundary

The collector accepts only a port on IPv4 loopback. It uses HTTPS, a dedicated temporary authority and an exact receiver certificate pin. Normal chain and address validation must pass. The receiver requires a client certificate with client authentication usage, validates the chain and checks the exact authorized leaf. A different leaf from the same authority cannot act as either peer. The certificates are separate from OAuth clients, browser sessions, issuer keys and evidence-signing keys.

The test issues short-lived certificates in memory and discards the authority key. Its isolated authority has no revocation or download service. The client disables redirects, proxies, cookies and trace-header propagation. The receiver disables request logging. Keep URLs, event keys, digests, documents, client credentials and any packet traces out of routine logs. Even a redacted projection may contain public identifiers. Run the exercise without request tracing or untrusted instrumentation.

## Receipt contract

One receiver accepts one of `Platform`, `Browser` or `Ticket`. The resource is `/v1/audit/{journal}/{key}`, where the key is the 64-character uppercase SHA-256 hex stem of the final handoff file. Use the [publisher mapping](audit-integrity.md#investigate-findings). A correlation ID cannot serve as the deduplication key. The receiver checks journal, key shape and the stored version-one envelope. It refuses query parameters, cookies and Authorization headers.

| Operation | Request | Accepted response |
| --- | --- | --- |
| HEAD | No document. Ask whether this exact resource is present. | HTTP 200 with one matching strong ETag confirms custody. Only HTTP 404 permits a subsequent PUT. |
| PUT | Exact version-one JSON bytes, `application/json`, explicit length from 1 to 8,192 bytes, no content encoding. | HTTP 204 with one matching strong ETag after durable storage or identical replay. |

The ETag is the uppercase SHA-256 hex digest of the complete document surrounded by double quotes. The event key identifies the event while the ETag identifies the bytes. A missing, repeated, weak or mismatched tag cannot confirm delivery. Response bodies are never used. The client caps response headers at 4 KiB.

The receiver writes a private temporary file, flushes it to disk, publishes without replacement, compares the stored bytes and synchronizes its directory before replying. Concurrent identical PUTs converge on one final file. Different bytes at the same key produce a conflict. HEAD reads the stored copy, checks its envelope and synchronizes the directory before reporting success. Restart the receiver on the same private directory to recover receipts. This design trusts the receiver's filesystem and its operator. A receipt describes the copy at observation time. Use [independently signed evidence](audit-evidence.md) for comparison against a trusted frozen baseline.

## Reconcile and recover

1. Use a stable, consistent view of a single store and its private directory. Match completed ledger rows in native event-ID order, excluding pending work. Each page reads up to 129 receipts, including one lookahead, and the journal projection for up to 128 documents. Verify the private files using the [integrity checks](audit-integrity.md). Any missing source, changed, missing, unsafe or oversized file blocks the whole page before the first request.
2. Reconcile with HEAD only. To deliver, use the same procedure with writes explicitly enabled in the rehearsal. A missing item permits one PUT. After a lost response, timeout or temporary refusal, wait 250 ms, probe again, and replay once only if still missing. An explicit 429 or 503 with Retry-After defers work. A second uncertain write ends the pass. A later invocation starts again with HEAD.
3. Stop at the first unconfirmed item. Record only the outcome, examined count, confirmed prefix count and continuation flag. A successful page covers that page alone. Start at zero and advance after each confirmed page while more rows remain. Page 8,191 with more rows means incomplete coverage. Repeated offsets grow expensive at high volume. A changing source can shift rows between pages.
4. Keep the original ledger and files unchanged during recovery. An interrupted or canceled pass may have committed remotely. Reconcile the same page on a stable view. Never clear dispatch rows, repeat business operations or replace conflicting evidence to force success.

| Result | Operator action |
| --- | --- |
| Confirmed | Reconcile the confirmed count and continue if more pages remain. |
| Empty | Check journal selection, page number and queue status. No delivery was established. |
| LocalFinding or Oversized | Preserve originals. Use local integrity diagnostics and investigate the projection or size before retrying. |
| Missing | A read-only probe found a gap. Check the intended receiver before any write. |
| Conflict | Preserve both copies and investigate the event, receiver, journal and version. |
| Rejected | Check identity, access policy and the exact response contract. Do not follow redirects or disable validation. |
| Deferred or Unavailable | Respect receiver backpressure, check availability and restore trust before a later pass. |
| Exception, timeout or cancellation | Treat the result as incomplete. Reconcile from stored receipts. Keep raw exceptions restricted. |

One page stages at most 1 MiB of documents. The collector sends sequential requests with a five-second request timeout and a cooperative 60-second page deadline. A blocked filesystem operation may exceed cancellation. These bounds are safeguards. They do not establish sustained throughput or recovery targets.

## Decisions before deployment

Security and deployment owners must approve the actual destination, per-journal authorization, independent trust anchors, revocation, rotation, restricted network routes, monitoring and durable receiver implementation. The data owner must approve fields, access, storage location, onward disclosure, retention, backups, deletion and legal holds. Rehearse disconnects, receiver replacement, conflicting copies and reconciliation at representative load. The loopback fixture cannot establish external custody or authorize production forwarding.
