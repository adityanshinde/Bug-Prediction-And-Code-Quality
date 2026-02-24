# Frontend Integration Instructions — BPCQB Backend

Base URL (local dev)
- Primary (HTTPS): `https://localhost:7212`
- Alternative (HTTP): `http://localhost:5078`
- Swagger (dev): `https://localhost:7212/swagger`

Overview
- This file lists the backend endpoints the frontend should use, DTO shapes, example requests/responses, and binding notes.
- Prefer `scanId` when available. If only `projectId` is provided, the backend resolves the latest scan for the project.
- Backend calls SonarCloud only during sync. Frontend never calls SonarCloud directly.

Common conventions
- Dates: ISO 8601 strings (UTC), e.g. `"2026-02-23T14:30:00Z"`.
- Quality gate status: `"PASS" | "WARN" | "ERROR" | null`.
- Risk levels: `"LOW" | "MEDIUM" | "HIGH"`.
- KPI numeric values: int or double; some values may be `null`.
- Error body: `{ "error": true, "message": "..." }` (backend follows standard error shapes).

Primary endpoints for Dashboard & Projects (frontend-first)

1) GET `/api/projects`
- Purpose: populate project selector (global header / projects page)
- Request: none
- Response (200):
```
[
  {
    "projectId": 1,
    "projectKey": "acme_proj",
    "name": "Acme Project",
    "repoUrl": "https://github.com/acme/proj",
    "organization": "acme_org",
    "lastAnalysisDate": "2026-02-19T04:51:15Z",
    "isActive": true
  }
]
```
- Frontend DTO (TypeScript):
```ts
interface ProjectDto {
  projectId: number;
  projectKey: string;
  name: string;
  repoUrl?: string;
  organization?: string;
  lastAnalysisDate?: string; // ISO
  isActive: boolean;
}
```

2) GET `/api/Dashboard/kpis?projectId=&scanId=`
- Purpose: single call for KPI cards + quality gate + risk (preferred for dashboard)
- Query: `scanId` (preferred) or `projectId` (backend resolves latest scan)
- Example response (200):
```
{
  "scanId": 456,
  "kpis": {
    "bugs": 34,
    "vulnerabilities": 5,
    "code_smells": 240,
    "coverage": 78.4,
    "duplicated_lines_density": 2.3,
    "ncloc": 12345
  },
  "qualityGate": "PASS",
  "risk": {
    "riskScoreId": 12,
    "scanId": 456,
    "riskScore": 58,
    "riskLevel": "MEDIUM",
    "calculatedAt": "2026-02-23T14:00:00Z"
  }
}
```
- TypeScript DTOs:
```ts
interface DashboardKpisDto {
  scanId: number;
  kpis: Record<string, number | null>;
  qualityGate?: string | null;
  risk?: RiskResult | null;
}
interface RiskResult {
  riskScoreId: number;
  scanId: number;
  riskScore: number;
  riskLevel: 'LOW'|'MEDIUM'|'HIGH';
  calculatedAt: string;
}
```
- UI guidance: format `coverage` as percent; map KPI key -> label/icon in frontend.

3) GET `/api/Dashboard/issue-distribution?projectId=&scanId=`
- Purpose: issue counts by severity for donut chart
- Response example:
```
{
  "scanId": 456,
  "total": 378,
  "bySeverity": { "MINOR": 240, "MAJOR": 100, "CRITICAL": 30, "BLOCKER": 8 }
}
```
- DTO:
```ts
interface IssueDistributionDto { scanId: number; total: number; bySeverity: Record<string, number>; }
```

4) GET `/api/Dashboard/overall-risk?projectId=&scanId=`
- Purpose: single risk object for card
- Response example:
```
{ "scanId":456, "risk": { /* RiskResult as above */ } }
```
- DTO: use `RiskResult` from above

5) GET `/api/Dashboard/recent-scans?projectId=&count=`
- Purpose: list of recent scans (for timeline / table)
- Query: `projectId` (required), `count` optional (default 10)
- Response example (200):
```
{
  "scans": [
    {
      "scanId": 789,
      "projectId": 123,
      "branch": "feature/x",
      "sonarAnalysisId": "a7b3",
      "status": "SUCCESS",
      "date": "2026-02-20T10:00:00Z",
      "commit": "a7b3c9f1",
      "reportUrl": "https://..."
    }
  ],
  "pagination": { "total": 42, "page": 1, "limit": 10 }
}
```
- DTOs:
```ts
interface ScanDto {
  scanId: number;
  projectId: number;
  branch: string;
  sonarAnalysisId?: string | null;
  status: string;
  date?: string | null;
  commit?: string | null;
  reportUrl?: string | null;
}
interface RecentScansResponse { scans: ScanDto[]; pagination: { total: number; page: number; limit: number; } }
```
- Note: `ScanDate`, `Commit` and `ReportUrl` columns were added to DB and SP `sp_GetScansByProject` updated. If you still receive `null`, run migrations.

6) GET `/api/scans/{projectId}`
- Purpose: scan history (server currently returns full list or use paged API if implemented)
- Response: `ScanDto[]` (same as above)

7) GET `/api/scans/dashboard/{scanId}`
- Purpose: aggregated dashboard DTO (metrics map + risk + quality gate)
- Response DTO (C# exists as `DashboardDto`):
```ts
interface DashboardDto {
  scanId: number;
  metrics: Record<string, number | null>;
  risk?: RiskResult | null;
  qualityGate?: QualityGateResult | null;
}
interface QualityGateResult {
  qualityGateId: number;
  scanId: number;
  status: string;
  ignoredConditions: boolean;
  rawJson?: string | null;
  createdAt: string;
}
```

8) GET `/api/scans/risk/project/{scanId}`
- Purpose: return risk result for scan (useful when only risk required)
- DTO: `RiskResult` above

9) GET `/api/scans/risk/modules/{scanId}`
- Purpose: module-level proxy data (placeholder returns metrics map currently)
- Response: `Record<string, number | null>` or array of module items

10) POST `/api/scans/sync` (enqueue sync)
- Purpose: trigger scan sync for a project (async worker) or bulk
- Request examples:
  - single: `{ "projectKey": "acme_proj", "branch": "main" }`
  - bulk: `{}` (enqueue preferred branch for all active projects)
- Response: `{ "enqueued": <number> }` (202 Accepted)

11) Admin & branch endpoints (use sparingly)
- POST `/api/branchadmin/refresh/project/{projectKey}` — updates branches for a project, returns counts & samples
- POST `/api/branchadmin/refresh/all` — refreshes branches for all projects
- POST `/api/projectsimport/from-org` — import projects from Sonar organization (admin)

Sync / Data lifecycle notes
- Frontend should call `POST /api/scans/sync` to start a new sync; processing is asynchronous — use `GET /api/SyncJobs/recent` to monitor jobs or poll `GET /api/scans/{projectId}` for new scans.
- Worker writes `Scan`, `ScanMetrics`, `IssueSnapshots`, `QualityGateResults`, `RiskScores` within a DB transaction.

Error handling and status codes
- 200 OK: success and JSON body
- 202 Accepted: enqueue actions (sync)
- 400 / 422: invalid payloads (frontend should show validation errors)
- 404: resource not found (e.g., no scans for project) — show empty state
- 429: rate-limit (frontend should back off)
- 500: internal error — show generic error and log details server-side

Recommended frontend binding patterns
- Dashboard: call `/api/Dashboard/kpis?scanId=<id>` as the single source for KPI cards + risk + quality gate.
- Charts: call `/api/Dashboard/issue-distribution` only when donut chart needed; reuse `/kpis` for values where possible.
- Recent scans table: call `/api/Dashboard/recent-scans?projectId=<id>&count=10`.
- Selectors: call `/api/projects` once and cache client-side; refresh on demand.
- Polling: if you poll for sync, use exponential backoff and respect `429`.

Testing & verification
- Run the backend and open Swagger at `https://localhost:7212/swagger` to inspect exact property names and example responses.
- To verify DB fields: run `EXEC sp_GetScansByProject @ProjectId = <id>` — ensure `ScanDate`, `Commit`, `ReportUrl` columns are present.

Frontend codegen / mapping
- You can generate TypeScript interfaces using the DTO shapes above, or use OpenAPI generator once the backend Swagger is present.
- Suggested TypeScript file: `src/api/types.ts` containing the DTOs above.

Quick example (axios) — get KPIs
```ts
import axios from 'axios';
const api = axios.create({ baseURL: 'https://localhost:7212' });
export async function getKpis(scanId?: number, projectId?: number) {
  const params: any = {};
  if (scanId) params.scanId = scanId;
  else if (projectId) params.projectId = projectId;
  const res = await api.get('/api/Dashboard/kpis', { params });
  return res.data as DashboardKpisDto;
}
```

Appendix — file references in repo
- Controllers: `Controllers/DashboardController.cs`, `Controllers/ScansQueryController.cs`, `Controllers/ScansController.cs`, `Controllers/ProjectsController.cs`.
- Repositories: `Repositories/ScanRepository.cs`, `Repositories/ProjectRepository.cs`.
- Models/DTOs: `Models/DashboardDto.cs`, `Models/Scan.cs` (includes `ScanDate`, `Commit`, `ReportUrl`), `Models/Project.cs`, `Models/RiskResult.cs`, `Models/QualityGateResult.cs`, `Models/IssueSnapshot.cs`.
- DB migrations: `migrations/20260223_add_scan_commit_reporturl.sql` (adds DB columns and updates `sp_GetScansByProject`).

Contact / support
- If a DTO mismatch occurs, inspect Swagger and contact backend owner. For rapid fixes I can scaffold missing endpoints or TypeScript interfaces.

---
Generated by: GitHub Copilot
