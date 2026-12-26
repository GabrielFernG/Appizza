# Phase 8 Autonomous Completion Checklist

| ID | Requirement | Status | Evidence / next action |
|---|---|---|---|
| T01 | Dependency Security | COMPLETE | ASP.NET/Identity/OpenAPI packages updated; restore, vulnerability scan and API build pass without audit suppression. |
| T02 | Reporting Persistence | IMPLEMENTED | `reporting.daily_projection`, unique tenant/date/metric index, watermark upsert processor and Migration 20 generated. Run clean-install/upgrade validation against disposable PostgreSQL. |
| T03 | Reporting Financial Correctness | IMPLEMENTED | Tenant-local dates, ApprovedAt, completed refund execution time and distinct refund cardinality enforced. Add deterministic financial integration matrix. |
| T04 | Establishment Settings Certification | IMPLEMENTED | Editor, semantic validation, version and audit implemented; integration/E2E certification pending. |
| T05 | Identity Administration Backend | IMPLEMENTED | Tenant-scoped create/update/status/password endpoints with permission checks, optimistic versions, session revocation, audit and last-admin protection. Role mutation contracts remain. |
| T06 | Identity Administration Frontend | IMPLEMENTED | Users screen loads roles, creates users, edits names, toggles status, resets passwords and assigns roles through typed contracts; dedicated component/E2E certification remains. |
| T07 | Integration and E2E | NOT STARTED | Add dedicated Settings, Identity and Reporting suites and extend runner. |
| T08 | Consolidated Validation | IN PROGRESS | Execute consolidated runner after new suites. |
| T09 | Final Review | NOT STARTED | Review security, migrations, contracts, docs and publish. |

Migration baseline: 19. Migration 20 is authorized exclusively for Reporting Foundation.
