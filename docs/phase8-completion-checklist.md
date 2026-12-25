# Phase 8 Autonomous Completion Checklist

| ID | Requisito | Estado | Evidência / próxima ação |
|---|---|---|---|
| T01 | Dependency Security | COMPLETE | Direct ASP.NET/Identity/OpenAPI packages updated to 10.0.16/2.13.0; restore and API build PASS without suppressing NuGet Audit. |
| T02 | Reporting Persistence | IMPLEMENTED | `reporting.daily_projection` model, unique tenant/date/metric index, idempotent watermark upsert processor and Migration 20 generated. Installation/upgrade execution remains to be run against disposable PostgreSQL. |
| T03 | Reporting Financial Correctness | IMPLEMENTED | Tenant-local date boundaries, ApprovedAt, refund execution completion time and distinct refund cardinality are enforced; integration monetary matrix still required. |
| T04 | Establishment Settings Certification | IMPLEMENTED | Editor, validation, version, audit and frontend tests are green; integration/E2E certification remains. |
| T05 | Identity Administration Backend | IN PROGRESS | Read contract and temporal roles exist; mutation contracts still need implementation with last-admin and privilege-escalation guards. |
| T06 | Identity Administration Frontend | NOT STARTED | Criar telas e testes após contratos backend. |
| T07 | Integration and E2E | NOT STARTED | Expandir runner e cenários reais. |
| T08 | Consolidated Validation | IN PROGRESS | Executar runner após as novas suítes. |
| T09 | Final Review | NOT STARTED | Revisar segurança, migrations, documentação e publicar commits. |

Migration baseline: 19. Migration 20 autorizada exclusivamente para Reporting Foundation.
