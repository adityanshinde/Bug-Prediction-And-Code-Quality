# Project Workflow — Bug Prediction & Code Quality Backend

This document describes the API flows implemented so far, where each API fetches data from, what it persists, which services/repos/SPs are involved, and error/transaction behavior. Use this as the developer reference for integration and debugging.

---

## High-level architecture

- Controllers ? Services ? Repositories ? Database (Stored Procedures)
- Sonar integration handled by `SonarService` (returns raw JSON). Token loaded from `secrets.json` (`Sonar:Token`).
- All DB access uses ADO.NET (`Microsoft.Data.SqlClient`) and stored procedures. `AdoHelper` provides connection handling.
- Key repositories: `ProjectRepository`, `ScanRepository`, `BranchRepository`.
- Risk calculation isolated in `RiskService`.
- Background processing: in-memory `BackgroundTaskQueue` + `SyncWorker` (IHostedService) with persisted `SyncJobs` table for job tracking.
- Startup requeue: `StartupRequeueService` re-enqueues any `PENDING` jobs on application start.

---

## Branch refresh admin endpoints

- `POST /api/branchadmin/refresh/project/{projectKey}` — refresh branches for a specific project.
- `POST /api/branchadmin/refresh/all` — refresh branches for all projects.

Behavior
- For each project the controller calls `SonarService.GetProjectBranchesRawAsync(projectKey)` and parses `branches` array.
- Persists branches via `BranchRepository.InsertBranchesAsync(projectId, branches)` which deletes existing branches for that project and inserts the new list inside a transaction.
- Returns counts and sample branch entries for verification.

---

## Data model (important tables)

- `Projects` (ProjectId, ProjectKey, Name, RepoUrl, Organization, LastAnalysisDate, IsActive, CreatedAt, UpdatedAt)
- `Branches` (BranchId, ProjectId, Name, IsMain, Type, AnalysisDate, BranchUuid, CreatedAt)
- `Scans` (ScanId, ProjectId, Branch, SonarAnalysisId, ScanDate, Status, CreatedAt)
- `MetricDefinitions`, `ScanMetrics` (normalized metrics)
- `RiskScores` (RiskScoreId, ScanId, RiskScore, RiskLevel, CalculatedAt)
- `QualityGateResults` (QualityGateId, ScanId, Status, IgnoredConditions, RawJson)
- `IssueSnapshots` (IssueSnapshotId, ScanId, IssueKey, Severity, IssueType, Component, Message)
- `SyncJobs` (JobId, ProjectKey, Branch, Status, EnqueuedAt, StartedAt, CompletedAt, Message)

Stored procedures used (common)
- `sp_InsertProject`, `sp_GetProjects`
- `sp_InsertBranch`, `sp_GetBranchesByProject`, `sp_DeleteBranchesByProject`
- `sp_InsertScan`, `sp_UpdateScanStatus`, `sp_GetScansByProject`
- `sp_InsertScanMetric`, `sp_GetMetricsByScan`
- `sp_InsertRiskScore`, `sp_GetRiskByScan`
- `sp_InsertQualityGate`, `sp_GetQualityGateByScan`
- `sp_InsertIssueSnapshot`, `sp_GetIssuesByScan`
- `sp_GetDashboardData` (returns metrics, risk, quality gate result as multiple result sets)
- `sp_InsertSyncJob`, `sp_UpdateSyncJobStatus`, `sp_GetRecentSyncJobs` (optional)

---

## 1) GET /api/projects

- Controller: `ProjectsController.Get`
- What it does: Returns all active projects from DB.
- Flow:
  1. Controller calls `IProjectRepository.GetProjectsAsync()`.
  2. `ProjectRepository` executes `sp_GetProjects` via ADO.NET and maps rows to `Project` model.
  3. Controller returns list to client.
- DB: `Projects` table read only.
- Errors: Any DB error -> 500 returned; call stack logged via ILogger.

---

## 2) POST /api/projects

- Controller: `ProjectsController.Post`
- What it does: Inserts a new project record.
- Flow:
  1. Validates `ProjectKey` and `Name` in request.
  2. Calls `IProjectRepository.InsertProjectAsync(project)`.
  3. `ProjectRepository` calls `sp_InsertProject` passing `@ProjectKey`, `@Name`, `@RepoUrl`, `@Organization`, `@LastAnalysisDate`.
  4. SP inserts row and returns `SCOPE_IDENTITY()`.
  5. Controller returns `201 Created` with created project.
- DB: `Projects` table write.
- Notes: Stored procedure signature must include `@Organization` and `@LastAnalysisDate`.

---

## 3) POST /api/projectsimport/from-org

- Controller: `ProjectsImportController.ImportFromOrg`
- Purpose: Import all projects for an organization from SonarCloud and store/update them in `Projects` and `Branches` tables.
- Request: `{ "organization": "org_key" }`
- Flow (high level):
  1. Controller calls `SonarService.GetProjectsByOrganizationRawAsync(organization)`.
     - Implementation uses Sonar endpoint `/api/components/search?organization=...&qualifiers=TRK` (works with typical tokens).
  2. Parse returned JSON `components[]`.
     - For each component read: `key`, `name`, optional `url`, `organization`, and `lastAnalysisDate`.
     - Normalize `lastAnalysisDate` (handles `+0000` timezone format) and parse to UTC DateTime.
  3. For each component:
     - Check existing project via `ProjectRepository.GetProjectByKeyAsync(key)`.
     - If exists: update `Organization`, `RepoUrl`, and `LastAnalysisDate` if missing or older using repository update methods.
     - If not exists: call `ProjectRepository.InsertProjectAsync(project)` which calls `sp_InsertProject` to insert all fields.
  4. Branch discovery: call `SonarService.GetProjectBranchesRawAsync(projectKey)` ? parse `branches[]` (`name`, `isMain`, `type`, `analysisDate`, `branchId`) and persist via `BranchRepository.InsertBranchesAsync(projectId, branches)`.
  5. Return summary: counts of inserted, skipped, updated and sample parsed values.
- DB: inserts into `Projects` and `Branches`, updates existing rows as necessary.
- Error handling: logs Sonar call failures; controller returns `500` on unexpected errors.
- Notes: Ensures `Organization` and `LastAnalysisDate` persisted. Requires `sp_InsertProject` signature updated.

---

## 4) POST /api/scans/sync (enqueue)

- Controller: `ScansController.Sync`
- Purpose: Enqueue sync jobs for a project / all projects. The actual sync runs asynchronously by `SyncWorker`.
- Request examples:
  - Single project: `{ "projectKey": "adityanshinde_axios", "branch": "main" }`
  - All projects: `{}` (no `projectKey`)
- Flow:
  1. Validate request.
  2. If `projectKey` provided: persist a `SyncJobs` record and enqueue one `SyncJob(projectKey, branch, jobId)`.
  3. If no `projectKey`: for each active project, prefer branches from `Branches` table (select `IsMain` or most recent `AnalysisDate`) — create job per preferred branch, persist `SyncJobs` and enqueue.
  4. Return `202 Accepted` with number of enqueued jobs.
- DB: creates `SyncJobs` rows (status=PENDING).
- Note: enqueue-per-branch behavior reduces 404 failures due to wrong branch names.

---

## 5) Background worker — `SyncWorker` (IHostedService)

- Reads jobs from in-memory `BackgroundTaskQueue`.
- For each job:
  1. Mark sync job row `Status = IN_PROGRESS`, set `StartedAt`.
  2. Run full sync flow inside a `SqlTransaction` (Insert Scan, call Sonar, insert metrics/issues/quality gate, calculate & insert risk, update scan, commit).
  3. On success: mark `SyncJobs` row `Status = SUCCESS`, set `CompletedAt`.
  4. On failure: rollback transaction, attempt to mark scan `FAILED`, update `SyncJobs` with `Status = FAILED` and error message.
- The worker currently processes jobs sequentially; can be extended for concurrency.

---

## 6) Full sync worker flow (what worker does per job)

- Insert scan: `sp_InsertScan` (status IN_PROGRESS).
- Sonar calls (prefer job.Branch):
  - `GetMeasureComponentRawAsync(component=projectKey, metricKeys=...)` (if 404 on branch, worker may retry without branch or use branches table).
  - `GetQualityGateRawAsync(projectKey, branch)`
  - `GetIssuesRawAsync(projectKey, branch, ps=500)`
- Insert metrics: `sp_InsertScanMetric`
- Insert quality gate: `sp_InsertQualityGate`
- Insert issues: `sp_InsertIssueSnapshot` (multiple)
- Calculate risk: `RiskService.CalculateRisk(...)` and insert via `sp_InsertRiskScore`
- Update scan status to `SUCCESS` and commit transaction

---

## 7) GET /api/scans/{projectId}

- Controller: `ScansQueryController.GetScansByProject`
- What it does: Returns list of scans for the given `projectId`.
- Flow:
  1. Controller calls `ScanRepository.GetScansByProjectAsync(projectId)`.
  2. Method executes `sp_GetScansByProject` and maps rows to `Scan` model.
  3. Controller returns result.

---

## 8) GET /api/scans/dashboard/{scanId}

- Controller: `ScansQueryController.GetDashboard`
- What it does: Returns aggregated dashboard data for a given scan (metrics, risk, quality gate).
- Flow:
  1. Controller calls `ScanRepository.GetDashboardDataAsync(scanId)`.
  2. Repository calls `sp_GetDashboardData(@ScanId)` which returns 3 result sets:
     - Metrics (MetricKey, MetricValue)
     - RiskScores (for scan)
     - QualityGateResults (for scan)
  3. Repository maps all sets into `DashboardDto` (Metrics dictionary, RiskResult, QualityGateResult) and returns.
  4. Controller returns `200 OK` with DTO.

---

## 9) GET /api/scans/risk/project/{scanId}

- Controller: `ScansQueryController.GetRiskByScan`
- What it does: Returns risk score & level for a scan.
- Flow: controller calls `ScanRepository.GetRiskByScanAsync(scanId)` ? `sp_GetRiskByScan` ? maps `RiskResult` ? returns.

---

## 10) GET /api/scans/risk/modules/{scanId}

- Controller: `ScansQueryController.GetRiskModules`
- Current behavior: placeholder returning metrics by module-proxy (calls `GetMetricsByScanAsync(scanId)`).
- Future: implement module-level risk aggregation (requires additional data and SPs).

---

## 11) GET /api/scans/quality-gate/{scanId}

- Controller: `ScansQueryController.GetQualityGate`
- Flow: calls `ScanRepository.GetQualityGateByScanAsync(scanId)` ? `sp_GetQualityGateByScan` ? maps `QualityGateResult` ? returns.

---

## Error handling & logging

- All controllers use try/await with repository/service calls.
- Sync operation logs important events: sync start, Sonar failures, risk calculation, sync end.
- Tokens are never logged. `SonarService` logs only errors and includes response body on failure for debugging (not tokens).
- DB transaction ensures atomicity for sync. On errors, transaction rollback and scan status update to `FAILED`.

---

## Where code lives (important files)

- Controllers:
  - `Controllers/ProjectsController.cs` (GET/POST projects)
  - `Controllers/ProjectsImportController.cs` (POST import from Sonar org)
  - `Controllers/ScansController.cs` (POST /api/scans/sync, enqueues jobs)
  - `Controllers/ScansQueryController.cs` (GET scans/dashboard/risk/quality-gate)
  - `Controllers/SyncJobsController.cs` (GET /api/SyncJobs/recent)
  - `Controllers/BranchAdminController.cs` (POST branch refresh)

- Services:
  - `Services/SonarService.cs` (Sonar HTTP wrapper)
  - `Services/RiskService.cs` (risk calculation)
  - `Services/BackgroundTaskQueue.cs`, `Services/SyncWorker.cs`
  - `Services/StartupRequeueService.cs`

- Repositories:
  - `Repositories/ProjectRepository.cs`
  - `Repositories/ScanRepository.cs`
  - `Repositories/BranchRepository.cs`
  - `Helpers/AdoHelper.cs`

- Models & DTOs: `Models/*.cs` (`Project`, `Scan`, `Branch`, `DashboardDto`, `RiskResult`, `QualityGateResult`, `IssueSnapshot`, ...)

- DB migrations and SQL examples: `migrations/` and `DATABASE_ENTERPRISE_SCHEMA.md`.

---

## Testing and validation tips

- To validate Sonar fields use Postman with the same token configured in `secrets.json`.
- Use Swagger (`/swagger`) to exercise endpoints locally.
- After import, verify `Projects` and `Branches` table contents and `LastAnalysisDate` with SQL query.
- For sync, ensure `sp_*` stored procedures exist and accept expected parameters. Check `sp_GetDashboardData` returns the expected 3 result sets.

---

## Next recommended tasks (short)

1. Add unit tests for `RiskService` and parsing of Sonar dates.
2. Add integration tests that run `POST /api/projectsimport/from-org` and `POST /api/scans/sync` against a test DB.
3. Add global exception middleware to standardize responses.
4. Implement module-level risk endpoints and metrics history (trend API).

---

This file reflects the implemented APIs and the data flows to date. Update this document as you add new endpoints or change stored procedure signatures.
