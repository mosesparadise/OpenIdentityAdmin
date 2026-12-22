# Interface verification

[Task register](tasks.md) · [Acceptance criteria](spec.md)

The UI gate runs `npm run build` in IdentityPlatform.Admin.Ui and `python3 scripts/verify_admin_ui.py` from the repository root. Browser entries name the Aspire administrator test filter, engines and providers actually exercised. Independent reviewer comments concern source unless stated otherwise. Human accessibility, timing and visual sign-off require separate evidence.

- T001 · FR-01, FR-19, NFR-09. Architecture and UX review identified ambiguous draft filters, empty later pages and focus moving during edits. Paging now uses the collection’s submitted query. Pending edits have a visible status and recovery distinguishes empty states. The UI gate, code quality and administrator build passed after correcting test formatting. Test review added a superseded successful search and keyboard submission after paging. ApplicationListBrowserTests and ApplicationPresentationBrowserTests passed all four cases per engine on Chromium and WebKit with PostgreSQL and SQL Server, including failure recovery, history restoration, both themes and expiry.
