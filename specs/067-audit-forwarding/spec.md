# Downstream audit forwarding rehearsal

An operator needs to distinguish private file delivery from independent receiver custody. Exercise one journal at a time against a disposable local receiver using synthetic evidence. Preserve all source rows, original files and delivery state.

- FR-12, NFR-08. Authenticate both peers independently of the application. Limit the collector to authenticated IPv4 loopback with one fixed receiver. Do not forward cookies, credentials, raw journal data or paths. Keep results aggregate.
- FR-12, NFR-02/03. Inspect only bounded pages of completed handoffs. Compare each private file to its canonical projection. Reject a damaged or oversized page before sending even one event.
- FR-12, NFR-06. Acknowledge only durable matching bytes. Deduplicate identical requests. Do not overwrite conflicts. Reconcile after interrupted delivery, restart or lost replies. Keep retries bounded and distinguish incomplete work.
- NFR-02/08. Run real mutual TLS and both providers. Document the wire format, custody boundaries and prerequisites for a real destination.

The deliverable is an executable rehearsal with an internal collector and a test-only receiver. No production registration, configuration switch, network target, external disclosure, background service, schema change, deletion or new management API is authorized.
