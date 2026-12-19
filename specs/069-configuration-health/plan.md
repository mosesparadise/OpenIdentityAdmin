# Implementation plan

Use the existing explicit Migrator operation boundary with the selected Platform provider, schema readiness and a deadline. Emit one JSON page after a successful read. Use a serializable read transaction, finite native metadata projections and batched exact catalogue resolution. Share catalogue parsing and profile validators with management reads. Never materialize client secrets, public key sets or arbitrary application properties. Report only safe application IDs, fixed rule codes, page metadata and observation time.

Keep checks in Infrastructure under Features, and command binding in Migrator. No migration, endpoint, permission, startup service, session database or live issuer change. The constitution and approved registration, expiry and catalogue policy apply. Test one real executable invocation and adversarial stored data per provider. Preserve selection, static quality and coverage controls.
