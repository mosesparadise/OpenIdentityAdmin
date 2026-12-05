# Custom role creation tasks

| Task | Requirement | Acceptance |
| --- | --- | --- |
| T001 | FR-06/12. Guarded native creation and audit | Current grant, fresh MFA, complete validated name, reserved aliases, duplicate names, bounded concurrent creation and audit rollback on both providers. |
| T002 | FR-11/16. API and cookie proxy | Strict request and response, origin and antiforgery checks, grant-filtered Scalar and Swagger UI documents and generated types. |
| T003 | FR-06, NFR-12. Roles workspace | Create, cancel, recover from validation errors and find the new custom role through the shipped browser. |
| T004 | NFR-11. Acceptance | Provider, Chromium, WebKit, deployed Aspire and aggregate coverage checks on the reviewed change. |
