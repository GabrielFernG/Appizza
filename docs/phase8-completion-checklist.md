# Phase 8 Autonomous Completion Checklist

| ID | Requirement | Status | Evidence / next action |
|---|---|---|---|
| T01 | Dependency Security | COMPLETE | ASP.NET/Identity/OpenAPI packages updated; restore, vulnerability scan and API build pass without audit suppression. |
| T02 | Reporting Persistence | COMPLETE | Clean installation and migration 19-to-20 upgrade pass against disposable PostgreSQL; projection table, unique index and migration model are verified. |
| T03 | Reporting Financial Correctness | IMPLEMENTED | Tenant-local dates, ApprovedAt, completed refund execution time and distinct refund cardinality enforced. Add deterministic financial integration matrix. |
| T04 | Establishment Settings Certification | IMPLEMENTED | Editor, semantic validation, version and audit implemented; integration/E2E certification pending. |
| T05 | Identity Administration Backend | IMPLEMENTED | Tenant-scoped user and role mutation endpoints include permission whitelisting, optimistic versions, session revocation, audit, temporal assignments and last-admin protection. Focused Identity/Settings certification: 2/2 PASS. |
| T06 | Identity Administration Frontend | IMPLEMENTED | Users screen loads roles, creates users, edits names, toggles status, resets passwords and assigns roles through typed contracts; permissions query contract is now exposed for the role editor. Dedicated component/E2E certification remains. |
| T07 | Integration and E2E | IN PROGRESS | Migration certification is green; dedicated Identity/Settings/Reporting integration and browser suites remain. |
| T08 | Consolidated Validation | IN PROGRESS | Execute consolidated runner after new suites. |
| T09 | Final Review | NOT STARTED | Review security, migrations, contracts, docs and publish. |

Migration baseline: 19. Migration 20 is authorized exclusively for Reporting Foundation.

Latest evidence (2026-12-25): API build PASS; `Phase8IdentitySettingsCertification` previously passed 2/2. Docker is available only when executed with the approved outside-sandbox context (`desktop-linux`); sandbox access to `~/.docker` is denied. A retried focused integration run reached test-host startup but produced no completion output and was stopped for diagnosis. Operations Vitest remains 57/57 PASS and frontend build PASS. Last-administrator protection now resolves effective `identity.users.manage`/`identity.roles.manage` permissions with temporal assignments instead of relying on a role name. Remaining Phase 8 work is certification of the broader Identity role editor, Settings concurrency matrix, Reporting financial/projection matrix, and real-browser suites; no claim of Phase 8 completion is made yet.
