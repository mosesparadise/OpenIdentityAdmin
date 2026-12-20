# Implementation plan

## Summary and technical context

Deliver FR-13 through .NET 10, existing Platform storage and the React console. Keep ApiDirectoryRead, browser generation checks and the mutation authority boundary. Generate the v1 browser client. Preserve both reference UIs and existing versions.

## Constitution check

Read-only transactions enforce live grants. A mutation owns a separate native write, rechecks current authority and records FR-12 intent. Reuse the existing evaluation, fixed reason set and revision fence. Protect credentials, session tokens and private source data. Use bounded queries, deadlines and cancellation. Test both providers and the real browser boundary with synthetic records. No dependency or release policy change.

## Project structure

Core owns public vocabulary, Infrastructure owns evaluation and projection, Admin API and BFF own separate authorization and validation, Admin UI owns the journey. Tasks follow dependency order. Review each staged diff and run its targeted checks before committing. Record review outcomes and outstanding verification separately.
