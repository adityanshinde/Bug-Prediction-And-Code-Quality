# Project Understanding — Bug Prediction & Code Quality Backend

This document is a detailed single-reference guide to the backend service. It explains architecture, data model, API flows, storage, operational runbooks, troubleshooting and next development steps so any developer/operator can understand and work with the project quickly.

Table of contents
- Overview & goals
- Architecture and components
- Data model and important tables
- API reference and end-to-end flows (detailed)
- Sonar integration details and date parsing
- Background processing & job lifecycle
- Stored procedures and expected signatures
- Deployment, configuration and secrets
- Operational playbook (runbook)
- Troubleshooting & common errors
- Testing strategy
- Future improvements and roadmap

---

## Overview & goals

This service integrates with SonarCloud to collect project data, branch metadata, measures (metrics), issues and quality gate results. It stores normalized metrics, snapshots issues and computes a simple risk score for each scan. The system is built to be:
- Reliable: DB writes are transactional; jobs persisted for visibility and restart.
- Observable: job table, logs and endpoints for monitoring.
- Extensible: repository/service patterns and stored procedures enable clear boundaries.

Primary goals
- Keep a local history of Sonar scans and metrics for dashboards.
- Compute and persist a risk score per-scan for reporting and alerts.
- Provide admin & operational APIs for import, branch refresh and job management.

---

## Architecture and components

High level
- Client apps (web UI or manual) call our REST APIs.
- Controllers validate input and orchestrate work.
- `SonarService` performs HTTP calls to SonarCloud (typed HttpClient with Basic auth using token from config).
- Repositories (ADO.NET) call stored procedures for all DB reads/writes.
- `BackgroundTaskQueue` holds in-memory SyncJobs; `SyncWorker` dequeues and executes the full sync flow.
- `StartupRequeueService` re-enqueues pending jobs after application start.

Component responsibilities
- Controllers: HTTP contract, validation, enqueueing.
- Services: integration with external systems (Sonar) and domain logic (RiskService).
- Repositories: atomic DB operations using stored procedures. They do not call Sonar.

Sequence (enqueue + worker)
1. Client -> POST /api/scans/sync (controller enqueues job(s), persists `SyncJobs`).
2. Background worker dequeues job -> marks `IN_PROGRESS` -> opens transaction -> runs Sonar calls -> writes scan/metrics/issues/risk -> commits -> marks job `SUCCESS`.
3. On failure worker rolls back and marks job `FAILED` with message.

---

## Data model and important tables (detailed)

Projects
- Columns: `ProjectId (PK)`, `ProjectKey` (Sonar project key), `Name`, `RepoUrl`, `Organization`, `LastAnalysisDate` (UTC), `IsActive`, `CreatedAt`, `UpdatedAt`.

Branches
- Purpose: store branch metadata discovered via Sonar `/api/project_branches/list`.
- Columns: `BranchId (PK)`, `ProjectId (FK)`, `Name`, `IsMain (bit)`, `Type` (LONG/SHORT), `AnalysisDate` (UTC), `BranchUuid`, `CreatedAt`.

Scans and artifacts
- `Scans`: `ScanId`, `ProjectId`, `Branch`, `SonarAnalysisId` (Sonar analysis identifier), `ScanDate`, `Status` (IN_PROGRESS/SUCCESS/FAILED), `CreatedAt`.
- `ScanMetrics`: normalized metrics per-scan (`ScanId`, `MetricKey`, `MetricValue`).
- `IssueSnapshots`: one row per issue captured at scan time.
- `QualityGateResults`: raw JSON + status per-scan.
- `RiskScores`: `ScanId`, `RiskScore`, `RiskLevel`, `CalculatedAt`.

Sync jobs
- `SyncJobs`: persistent queue entries for monitoring and restart. Fields: `JobId`, `ProjectKey`, `Branch`, `Status`, `EnqueuedAt`, `StartedAt`, `CompletedAt`, `Message`.

Indexes & constraints
- Ensure FK from `Branches.ProjectId` -> `Projects.ProjectId`.
- Add indexes on `Scans(ProjectId, CreatedAt)`, `SyncJobs(Status, EnqueuedAt)` for fast job lookup.

---

## API reference & end-to-end flows (detailed)

1) POST /api/projectsimport/from-org
- Body: `{ "organization":"org_key" }`.
- Steps:
  - Call `SonarService.GetProjectsByOrganizationRawAsync` ? `/api/components/search?organization=...&qualifiers=TRK`.
  - For each component: parse `key,name,url,organization,lastAnalysisDate`.
  - Insert or update using `sp_InsertProject` (must accept `@Organization`, `@LastAnalysisDate`).
  - For each project call `SonarService.GetProjectBranchesRawAsync(projectKey)` and persist branches.
- Return: counts of inserted/updated and a sample of parsed items.

2) POST /api/scans/sync
- Body optional: `{ "projectKey":"...", "branch":"..." }`.
- Controller logic:
  - If projectKey provided: pick branch = request branch or preferred stored branch.
  - If not provided: for each active project determine preferred branch (IsMain else most recent AnalysisDate), persist SyncJobs and enqueue.
  - Return 202 Accepted with enqueued count.

3) Worker flow (per job) — SyncWorker
- Mark job IN_PROGRESS.
- Begin DB transaction.
- Insert scan row via `sp_InsertScan` (status IN_PROGRESS) -> get `ScanId`.
- Call Sonar measures: `/api/measures/component?component={projectKey}&metricKeys=...&branch={branch}`.
  - If Sonar returns NotFound for branch, worker may retry without branch or use Branches table; logs full response.
- Parse returned measures and call `sp_InsertScanMetric` for each metric.
- Call `/api/qualitygates/project_status?projectKey=...&branch=...`, persist via `sp_InsertQualityGate` (raw json + status).
- Call `/api/issues/search?componentKeys=...&ps=500&p=1&branch=...` and insert issues via `sp_InsertIssueSnapshot`.
- Calculate risk using `RiskService.CalculateRisk(metrics)` and insert via `sp_InsertRiskScore`.
- Update scan status to SUCCESS and commit TX.
- On exception, rollback TX and mark `Scan` and `SyncJobs` as FAILED with error message.

4) Query APIs (reads)
- `GET /api/projects` — returns persisted projects.
- `GET /api/scans/{projectId}` — returns scans for project.
- `GET /api/scans/dashboard/{scanId}` — returns DashboardDto (metrics map, risk, quality gate). Uses `sp_GetDashboardData` returning multiple result sets.
- `GET /api/SyncJobs/recent` and `GET /api/SyncJobs/{id}` — job monitoring.
- `POST /api/SyncJobs/{id}/retry` — re-enqueue job.
- `POST /api/branchadmin/refresh/project/{projectKey}` and `/refresh/all` — refresh branches from Sonar and persist.

Sample cURL (enqueue all)

curl -X POST https://localhost:7212/api/scans/sync -H "Content-Type: application/json" -d '{}' \
  -v

Sample cURL (single project)

curl -X POST https://localhost:7212/api/scans/sync -H "Content-Type: application/json" -d '{"projectKey":"adityanshinde_axios","branch":"v1.x"}'

---

## Sonar integration details and date parsing

Endpoints used
- `/api/components/search?organization=...&qualifiers=TRK` — list projects for organization.
- `/api/project_branches/list?project={projectKey}` — list branches for a project (name, isMain, type, analysisDate, branchId).
- `/api/measures/component?component={key}&metricKeys=...&branch={branch}` — fetch metrics for a component and branch.
- `/api/qualitygates/project_status?projectKey=...&branch=...` — quality gate status.
- `/api/issues/search?componentKeys=...&ps=...` — issues list.

Authentication
- Basic auth header: base64 of `SONAR_TOKEN:`. Token loaded from `secrets.json` key `Sonar:Token`.
- Token must have `Browse` permission for project to list branches.

Date parsing notes
- Sonar returns timestamps like `2026-02-19T04:51:15+0000` (offset without colon). Parser normalizes `+0000` into `+00:00` before DateTimeOffset parsing.
- All dates stored as UTC (`DateTime` in UTC in DB).

---

## Background processing & job lifecycle (detailed)

Job lifecycle
- Created: controller inserts `SyncJobs` with Status = `PENDING` and EnqueuedAt = now.
- Enqueued: controller calls `BackgroundTaskQueue.EnqueueAsync` (in-memory) with `SyncJob` record which includes jobId.
- Processed: `SyncWorker` dequeues, sets `IN_PROGRESS` with StartedAt, runs sync and sets `SUCCESS`/`FAILED` with CompletedAt.
- Restart recovery: `StartupRequeueService` queries SyncJobs where Status = `PENDING` and enqueues them on app start.

Queue implementation
- In-memory `ConcurrentQueue<SyncJob>` and `SemaphoreSlim` for signalling.
- Jobs persisted in `SyncJobs` table for visibility. If app restarts, in-memory queue is empty but StartupRequeueService will re-populate it from DB.
- Limitations: in-memory queue lost on crash; recommended to migrate to durable queue (Redis/Service Bus) for production.

Retry flow
- Admin API `POST /api/SyncJobs/{id}/retry` reads job row and creates a new job record and enqueues it.
- Worker writes error message to `SyncJobs.Message` on failure.

---

## Stored procedures and expected signatures (examples)

sp_InsertProject (example)
```sql
CREATE OR ALTER PROCEDURE sp_InsertProject
    @ProjectKey NVARCHAR(200),
    @Name NVARCHAR(200),
    @RepoUrl NVARCHAR(500),
    @Organization NVARCHAR(200) = NULL,
    @LastAnalysisDate DATETIME2 = NULL
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO Projects (ProjectKey, Name, RepoUrl, Organization, LastAnalysisDate)
    VALUES (@ProjectKey, @Name, @RepoUrl, @Organization, @LastAnalysisDate);
    SELECT SCOPE_IDENTITY() AS ProjectId;
END
GO
```

sp_InsertScan (example)
```sql
CREATE OR ALTER PROCEDURE sp_InsertScan
    @ProjectId INT,
    @Branch NVARCHAR(100),
    @Status NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO Scans (ProjectId, Branch, Status)
    VALUES (@ProjectId, @Branch, @Status);
    SELECT SCOPE_IDENTITY() AS ScanId;
END
GO
```

More SP examples are in `migrations/` and `DATABASE_ENTERPRISE_SCHEMA.md` — ensure signatures match code (LastAnalysisDate etc.).

---

## Deployment, configuration and secrets

Configuration sources
- `appsettings.json` (non-secret defaults), `secrets.json` for local dev (must be in .gitignore), and environment variables in production.
- Keys used:
  - `ConnectionStrings:DefaultConnection` or AdoHelper-specific setting.
  - `Sonar:Token` — SonarCloud token.
  - `Sonar:BaseUrl` optional (defaults to `https://sonarcloud.io/`).

Secrets management
- Do not commit `secrets.json`.
- In production use a secret store (Key Vault, AWS Secrets Manager, or environment variables in container orchestrator).

Hosting
- Kestrel with HTTPS is used locally. Deploy behind a reverse proxy (NGINX/Azure App Service) for production.
- Register hosted services (SyncWorker, StartupRequeueService) with DI in `Program.cs`.

---

## Operational playbook (runbook)

Common operations
- Populate DB/Run migrations:
  - Apply migrations in `migrations/` in order (Projects changes, Branches, SyncJobs, etc.).
- Import projects and branches:
  - POST `/api/projectsimport/from-org` with organization key.
- Trigger syncs:
  - Single: POST `/api/scans/sync` with projectKey/branch.
  - Bulk preferred branch: POST `/api/scans/sync` with `{}`.
- Monitor jobs:
  - GET `/api/SyncJobs/recent`.
  - GET `/api/SyncJobs/{id}` for details.
- Retry failed job:
  - POST `/api/SyncJobs/{id}/retry`.

Restart & recovery
- On app restart `StartupRequeueService` re-enqueues `PENDING` jobs.
- If some jobs repeatedly fail, inspect `SyncJobs.Message`, Sonar token permissions, and branch correctness.

Security
- Lock down `branchadmin` and `SyncJobs` endpoints in production (API key or proper auth). They are powerful admin ops.

---

## Troubleshooting & common errors (examples)

1) Sonar 404 "Component X on branch Y not found"
- Cause: wrong branch name used for Sonar call.
- Fix: refresh branches for project (POST `/api/branchadmin/refresh/project/{projectKey}`) or retry job with correct branch.

2) SQL error 8144 "too many arguments" when calling `sp_InsertProject`
- Cause: DB stored procedure signature is older and does not accept new parameters.
- Fix: update SP to accept `@Organization` and `@LastAnalysisDate`, or run migration SQL included.

3) Jobs stuck PENDING after restart
- Check logs from `StartupRequeueService`. Ensure DB reachable and `SyncJobs` rows are `PENDING`.

4) Permission / token errors from Sonar
- Ensure `Sonar:Token` has `Browse` permission. If listing branches fails, token lacks project permission.

---

## Testing strategy

Unit tests
- `RiskService` calculations should be unit tested with a matrix of metric values and expected risk levels.
- Date parsing logic for Sonar date formats.

Integration tests
- Use a disposable test DB and a mockable Sonar HTTP handler (or use a recorded Sonar response fixture) to test full import and sync flows.
- Tests should assert DB rows created (Scans, ScanMetrics, RiskScores).

Manual tests
- Use Swagger or curl to run import, refresh branches, enqueue syncs and observe DB and logs.

---

## Future improvements & roadmap (recommended)

Short term
- Add authentication for admin endpoints.
- Add scheduled branch refresh (daily) and optional scheduled sync jobs.
- Add retry/backoff policy inside worker for transient Sonar errors.

Medium term
- Replace in-memory queue with durable queue (Redis/Service Bus) and implement worker pool for concurrency.
- Add module-level risk calculations and richer dashboard endpoints (trend history).

Long term
- Observability: metrics (Prometheus), distributed tracing, alerting when job failure rate rises.
- Multi-tenant support and role-based access controls for admin operations.

---

This document is intentionally long and detailed so new contributors can quickly onboard. Update it whenever you change major flow, DB schema, or operational behaviour.

