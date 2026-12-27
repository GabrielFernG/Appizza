# Phase 8 Autonomous Completion Checklist

| ID | Requirement | Status | Evidence / next action |
|---|---|---|---|
| T01 | Dependency Security | COMPLETE | ASP.NET/Identity/OpenAPI packages updated; restore, vulnerability scan and API build pass without audit suppression. |
| T02 | Reporting Persistence | COMPLETE | Clean installation and migration 19-to-20 upgrade pass against disposable PostgreSQL; projection table, unique index and migration model are verified. |
| T03 | Reporting Financial Correctness | IMPLEMENTED | Tenant-local dates, ApprovedAt, completed refund execution time and distinct refund cardinality enforced. Added deterministic projection idempotence/stale-watermark tenant-isolation certification; full financial matrix remains pending. |
| T04 | Establishment Settings Certification | IMPLEMENTED | Editor, semantic validation, version and audit implemented; integration/E2E certification pending. |
| T05 | Identity Administration Backend | IMPLEMENTED | Tenant-scoped user and role mutation endpoints include permission whitelisting, optimistic versions, session revocation, audit, temporal assignments and last-admin protection. Focused Identity/Settings certification: 2/2 PASS. |
| T06 | Identity Administration Frontend | IMPLEMENTED | Users screen loads roles, creates users, edits names, toggles status, resets passwords and assigns roles through typed contracts; permissions query contract is now exposed for the role editor. Dedicated component/E2E certification remains. |
| T07 | Integration and E2E | IN PROGRESS | Migration certification is green; dedicated Identity/Settings/Reporting integration and browser suites remain. |
| T08 | Consolidated Validation | IN PROGRESS | Execute consolidated runner after new suites. |
| T09 | Final Review | NOT STARTED | Review security, migrations, contracts, docs and publish. |

Migration baseline: 19. Migration 20 is authorized exclusively for Reporting Foundation.

Latest evidence (2026-12-26): with approved outside-sandbox Docker access, `Phase8IdentitySettingsCertification` completed 2/2 PASS in 16.8s using real Testcontainers PostgreSQL. The prior interruption was environmental (sandbox denied Docker context metadata and left orphaned test hosts), not a database lock or application deadlock. Operations Vitest remains 57/57 PASS and frontend build PASS. Last-administrator protection resolves effective `identity.users.manage`/`identity.roles.manage` permissions with temporal assignments instead of relying on a role name. Remaining Phase 8 work is certification of the broader Identity role editor, Settings concurrency matrix, Reporting financial/projection matrix, and real-browser suites; no claim of Phase 8 completion is made yet.

Latest implementation evidence (2026-12-26): the API outbox dispatcher now routes `order-submitted.v1`, `order-item-cancelled.v1`, `payment-attempt-approved.v1` and `refund-completed.v1` to the reporting projection rebuild using the existing Outbox/Inbox/advisory-lock path. `Phase8ReportingProjectionEventRegistryTests` was added to guard the four-event registry. The focused test host currently does not terminate reliably even for this non-container test (it reaches test discovery and then remains running), so execution is recorded as BLOCKED pending a controlled external run; no PASS is claimed from compilation alone.

Projection watermark hardening (2026-12-26): rebuilds now derive the watermark from the latest authoritative order, approved-payment and completed-refund timestamps included in the rebuild, rather than trusting only the Outbox event timestamp. This preserves stale-event protection while allowing valid delayed financial events to converge through replay. API build: PASS (0 warnings, 0 errors). End-to-end Testcontainers certification remains pending.

Same-watermark protection (2026-12-26): `ReportingProjectionProcessor` now requires a strictly newer watermark. Equal-watermark snapshots are ignored, preventing concurrent/replayed consumers from replacing an accepted projection with a different obsolete snapshot. The projection certification test now explicitly exercises that case. API and integration-test projects compile successfully; runtime Testcontainers execution remains pending.

Delayed-event regression (2026-12-26): authoritative rebuilds now have an explicit `authoritativeRebuild` path. This permits a valid delayed event to update a projection when the recomputed value changes but the maximum source timestamp remains T2, while ordinary equal-watermark replays remain rejected. The regression test covers 120 → 200, idempotent replay, and stale 120 protection. API and integration-test builds pass; runtime execution remains pending.

Follow-up certification required: execute two authoritative rebuilds concurrently with the same watermark and distinct snapshots under the existing tenant/date transaction and advisory-lock path; verify the serialized final snapshot is authoritative and no stale overwrite occurs. This remains a runtime integration gate, not claimed by compile-only evidence.

Identity hardening (2026-12-26): role revocation no longer relies on the role name `Administrador`. It evaluates effective administrative permissions after excluding the role being revoked, preserving users with another administrative role while protecting the last effective administrator. API build passes; focused runtime certification remains pending.

Role-permission hardening (2026-12-26): updating a role now rejects removal of both administrative capabilities when an active assignment would leave that user as the last effective administrator. This closes the indirect privilege-removal path through shared/custom roles. Concurrent PostgreSQL certification across status, role revocation, role edits, grants/denies and temporal expiry is still required.

Continuity matrix status (2026-12-26): direct role revocation, user deactivation and role-permission removal now evaluate effective permissions, but a shared tenant-scoped transaction/advisory lock across all mutation entry points and direct grant/deny endpoints must still be certified. No claim of concurrent atomicity is made until the PostgreSQL matrix executes.

Atomicity implementation (2026-12-26): user deactivation, role editing and role revocation now execute their last-administrator check and mutation inside a tenant-scoped PostgreSQL transaction protected by `pg_advisory_xact_lock`. This serializes those mutation paths across independent connections without schema changes. Runtime concurrency certification remains pending.

Controlled Identity run (2026-12-26): `dotnet test ... --filter FullyQualifiedName~Phase8IdentitySettingsCertification --blame-hang --blame-hang-timeout 45s` built successfully and reached test discovery, but the test host did not produce completion output before the controlled run was stopped. This is recorded as an execution blocker, not a PASS or functional failure.

Frontend progress (2026-12-26): Admin Users now exposes a typed create-role action using the existing `AdminFoundationApi.createRole` contract. Local validation was blocked by environment policy: PowerShell prevented `npm.ps1`, and `npm.cmd run build` hit esbuild access denial while resolving the Vite config. No backend or migration changes were made for this slice.

Settings atomicity (2026-12-26): establishment setting updates now perform version validation, mutation and audit insertion under a tenant-scoped PostgreSQL transaction with `pg_advisory_xact_lock`, preventing concurrent updates across independent connections from bypassing the optimistic version check. API build: PASS.

Frontend certification evidence (2026-12-26): Operations Vitest completed `20 files / 58 tests PASS`; `npm.cmd run build` completed typecheck and Vite production build successfully (353 modules). Admin Establishment real-browser runner started with the real harness but produced only environment startup diagnostics and remained without test output during the controlled window; it was stopped and remains pending external completion. No E2E PASS is claimed.

E2E harness diagnosis (2026-12-26): instrumented execution showed the previous HTTP 503 source was the API authentication fixed-window limiter. The runner performed more sign-ins than the default permit limit of 10 (admin, no-access user and all personas), so later persona sign-ins were rejected with empty-body 503 responses despite healthy API/PostgreSQL. The E2E-only environment now sets `AuthenticationRateLimit__PermitLimit=100`; production rate limiting is unchanged. Subsequent Admin Users execution reached Playwright; two tests passed, while the role-creation UI assertion revealed a separate render-state issue still requiring correction.
