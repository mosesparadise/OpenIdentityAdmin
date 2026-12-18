# Investigate audit events

Sign in to the administrator workspace and open **Audit history** at `/audit`. The API checks the current `audit.read` grant for every search and page. Auditor and PlatformAdministrator have it by default. Having access to Users, Access or the documentation does not grant audit access.

## Choose an audit journal

**Platform events** opens by default. It supports full platform GUIDs as actor and target filters.

**Browser transitions** records the start, reservation, establishment or denial of a sign-in, plus local logout, pending remote logout and return. **Session ticket mutations** records creation, renewal and revocation of administrator tickets. In these two journals, **Committed** means the transition was recorded. For example, `BrowserLoginDenied` with this outcome records a denied sign-in.

Session records show `unattributed` and omit object IDs. They cannot establish who initiated a change. Compare derived references across journals when investigating related events. Switching journals clears the previous search, report and selection. Each report covers one journal.

## Find events

1. Start with the last seven days or enter both UTC bounds. The start is inclusive and the end is exclusive. Use whole seconds and a maximum of 31 days.
2. Choose an exact action or outcome, or use a full actor or target GUID in Platform events. Case matters for event labels. For example, choose `ApplicationCreated` and enter the application's platform ID as the target. A client ID, username or email address is not a platform ID.
3. Select **Search**. Editing a filter clears the previous results. **Clear filters** starts a fresh seven-day search.
4. Compare the **Correlation** and **Related** values across events. Matching references indicate shared or linked operations. Each event has its own outcome. A reference is derived from the internal correlation ID and cannot be submitted as a recovery or registration code.
5. Use **Next page** or **Previous page** to read more. Results expire at the earlier of the browser and API deadlines. Search again to recheck access.

## Diagnose a search

Choose **Open report and export** from any results page. The report starts with the newest match for the applied filters and the exact UTC interval shown on the search. It reads up to 100 events. **Latest 100 matches. More events exist.** means the totals describe only that sample. Narrow the search window when you need more detail. **Back to events** rereads the original page.

- **Events by action** and **Events by outcome** show the count for each exact label. A lowercase outcome and a capitalized outcome may come from different event producers.
- **Activity by UTC date** shows active days in chronological order. Each bar shows that day's share of the sample. Select a day to inspect its events.
- **Trace reference** or **Trace related reference** finds events with that value in either reference field. This follows one link within the current report. An absent match cannot rule out events outside the sample or in a separate store.

Each selection replaces the preceding one. **Show all events** clears the selection. **Show more events** expands the visible list without changing the selected count.

## Save a selection

Review the **Selected events** count before using **Download JSON** or **Download CSV**. The file includes every selected row, including collapsed rows. Each download rechecks the original search against current permissions. If access expires or the sample changes, run the search again and review the new selection. A download request does not establish that the browser saved the file.

- `audit-events.json` contains the UTC interval, the full sample size, a truncation flag and an `events` array for the selection. Compare the array length with `sampleSize` to distinguish a selection from the full sample.
- `audit-events.csv` contains one header and one row per selected event. It omits sample metadata. Blank optional fields correspond to null values in JSON. Import identifiers and references as text to preserve them exactly.

The files use the same nine fields displayed in the report. Browser session data, expiry times, filters and cursors are excluded. Even redacted files can link activity to an account. Save only what is needed, restrict access to the file and remove it under the applicable deletion policy. Signing out or withdrawing access cannot recall a downloaded copy.

## API clients

On enabled management hosts, use a bearer-authenticated `GET /api/v1/audit-events`. The workspace uses same-origin cookies at `GET /bff/api/v1/audit-events`. Swagger UI and Scalar list the available filter values for authorized readers.

```http
GET /api/v1/audit-events?action=ApplicationCreated&from=2026-12-01T00%3A00%3A00Z&until=2026-12-08T00%3A00%3A00Z&pageSize=25 HTTP/1.1
```

Send each parameter once. Optional `actor` and `target` values are nonzero lowercase GUIDs with hyphens. Use `outcome` to narrow results. The default page size is 25, with a range of 1–100. Continue with `cursor` set to the response's `nextCursor` and unchanged filters and page size. Stop at null. The cursor preserves the UTC interval and includes a checksum to catch mixed searches. It conveys no authority.

Events are ordered by descending UTC second, then descending event ID in the database's native order. Continuation seeks below the last row. This is a live journal. Start a fresh search to see new events or late arrivals above the current position. Avoid caching responses or recording query strings in diagnostics.

A 400 indicates invalid filters or continuation. Sign in again on 401. Check the current grant on 403. For 503, verify API availability and the Platform migration state before retrying the read.

For session history, the file name starts with `audit-browser` or `audit-ticket`. The JSON file also identifies the journal. Session timestamps preserve fractional UTC seconds. Each download checks the selected journal again.

## Coverage and rollout

Apply the `AuditInvestigation` Platform migration with the existing migrator. It adds time, actor and target indexes and preserves the existing time index and audit rows. Schedule index creation for a suitable maintenance window on populated stores.

Platform events come from the Platform security audit journal. A null ID means no public identifier is available. Private registration selectors, session digests, raw correlation IDs, protocol client names and operation payloads stay out of the projection. A label of `withheld` means its vocabulary has not been approved for display.

Apply the `SessionAuditInvestigation` Sessions migration on each provider before deploying the new BFF. It adds an index on time and row ID to both session journals. Existing records remain in place. Schedule index creation for a suitable maintenance window. The BFF calls the API to check live audit access before and after its session query. If access changes or the API becomes unavailable, the BFF discards the results.

The BFF accepts `journal=browser` or `journal=ticket` on `GET /bff/api/v1/audit-events`. Omit the parameter for Platform events. A cursor belongs to one journal, filter set and time window. The direct API searches only Platform events. Its `GET /api/v1/audit-events/session-access` endpoint returns only an authorization deadline.

For controlled file handoff and retry, see [Audit delivery](audit-delivery.md). Downstream forwarding, retention, tamper evidence and broader operational diagnostics remain separate roadmap work.
