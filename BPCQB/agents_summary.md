# Agent Summary — Advanced Operator & Autonomous Agent Playbook

Purpose
-------
This file is an advanced, machine-friendly playbook for an autonomous agent (or developer) to continue development, test, and deploy the backend. It presents a clear, ordered checklist, commands, API contracts, DB expectations, operational behavior, recovery strategies, observability requirements, CI/CD guidance and extension points. Use it as the single source of truth when an agent must take actions without human clarification.

Top-level facts (quick)
- Platform: .NET 8 (C#) project at `C:\Aditya Dev Backup\BPCQB`.
- Runtime components: Web API, Background worker (IHostedService), in-memory queue, ADO.NET to SQL Server.
- External dependency: SonarCloud (token required: `Sonar:Token`).
- DB: SQL Server accessed via `AdoHelper` (connection string in config/secrets).

Actionable checklist (ordered, run this first)
1. Validate environment
   - Ensure .NET 8 installed: `dotnet --version` (should be 8.x).
   - Ensure SQL Server reachable and credentials available.
2. Apply DB migrations (in order)
   - Execute SQL files in `migrations/` on target DB. Example (Windows):
     - sqlcmd -S <server> -d <db> -U <user> -P <pass> -i migrations/20260219_add_lastAnalysisDate_to_projects.sql
     - sqlcmd -S <server> -d <db> -U <user> -P <pass> -i migrations/20260219_create_syncjobs_table.sql
     - sqlcmd -S <server> -d <db> -U <user> -P <pass> -i migrations/20260219_create_branches_table.sql
   - Confirm SPs exist: `SELECT OBJECT_NAME(object_id) FROM sys.procedures WHERE name LIKE 'sp_%'`.
3. Configure runtime secrets
   - Provide Sonar token: set env var `Sonar__Token` or put in `secrets.json` (dev only). Example JSON:
     {
       "Sonar": { "Token": "<SONAR_TOKEN>", "BaseUrl": "https://sonarcloud.io/" }
     }
   - Ensure DB connection string set: `ConnectionStrings__DefaultConnection` or adjust `AdoHelper` usage.
4. Build & run locally
   - `dotnet build` then `dotnet run` from project directory.
   - Check logs for: `SyncWorker started.`, `StartupRequeueService: enqueued N pending jobs`.

API contracts (precise)
- POST `/api/projectsimport/from-org`
  - Body: `{ "organization": "<orgKey>" }`
  - Behavior: import projects, persist LastAnalysisDate, discover branches and persist.
- POST `/api/scans/sync`
  - Body: `{ "projectKey": "<key>", "branch": "<branch>" }` (both optional)
  - If omitted `projectKey` enqueues preferred branch per project.
  - Returns: `202 Accepted` { enqueued: n }
- GET `/api/SyncJobs/recent` — list recent jobs
- GET `/api/SyncJobs/{id}` — job detail
- POST `/api/SyncJobs/{id}/retry` — creates and enqueues a retry job
- POST `/api/branchadmin/refresh/project/{projectKey}`
- POST `/api/branchadmin/refresh/all`
- GET `/api/scans/{projectId}` — list scans
- GET `/api/scans/dashboard/{scanId}` — aggregated dashboard DTO

Core runtime algorithms (concise, machine-usable)
- Preferred branch selection:
  1. If request included branch -> use it.
  2. Else read `Branches` for project: return first `IsMain==1`.
  3. Else return branch with max(AnalysisDate).
  4. Else fall back to literal string `'main'`.
- Worker sync (per job):
  - Mark job IN_PROGRESS; begin SQL transaction.
  - Insert scan (IN_PROGRESS) -> ScanId.
  - Call Sonar measures (component + branch). On NotFound: retry without branch or use Branches table fallback.
  - Insert metrics, issues, quality gate, compute risk, insert risk, update scan SUCCESS, commit.
  - On any exception -> rollback, try mark scan FAILED; update SyncJobs with error message.

Error handling & retries
- Transient HTTP errors: implement exponential backoff (recommended). Current code logs and fails job.
- Admin retry API creates a new job row and enqueues it for processing.
- Startup requeue: re-enqueue all `Status='PENDING'` jobs on app start.

Observability and metrics (what agent must add)
- Expose metrics:
  - job_enqueued_total, job_processed_total, job_failed_total, job_duration_seconds
- Log structured JSON with fields: `jobId`, `projectKey`, `branch`, `scanId`, `durationMs`, `status`, `errorMessage`.
- Application health endpoints: `/health/ready`, `/health/live` (recommended).

CI/CD sample (GitHub Actions snippet)
- Build, run migrations, run tests, publish:

```yaml
name: CI
on: [push]
jobs:
  build:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - name: Setup .NET
        uses: actions/setup-dotnet@v3
        with:
          dotnet-version: '8.0.x'
      - name: Restore
        run: dotnet restore
      - name: Build
        run: dotnet build --configuration Release --no-restore
      - name: Run migrations
        env:
          DB_CONN: ${{ secrets.DB_CONN }}
        run: |
          echo "Run SQL migrations using sqlcmd or a migration tool against DB_CONN"
      - name: Test
        run: dotnet test --no-build --verbosity normal
```

DB housekeeping & queries (agent-ready)
- Check pending jobs: `SELECT * FROM SyncJobs WHERE Status='PENDING' ORDER BY EnqueuedAt;`
- Requeue stuck jobs older than X hours: update `Status='PENDING'` for old `IN_PROGRESS` after manual investigation.
- Inspect last run metrics: `SELECT TOP 50 * FROM Scans ORDER BY CreatedAt DESC`.

Extensions for the agent (recommended next implementations)
- Durable queue adapter: implement `IBackgroundTaskQueue` backed by Redis or DB table queue.
- Retry policy in worker: add attempt count in `SyncJobs`, exponential backoff, and stop after N attempts.
- Scheduled branch refresh: hosted service to call branch-refresh for all projects nightly.
- Protect admin endpoints: add API key or JWT authentication.

Pointers to key files (for fast navigation)
- `Program.cs` — DI & hosted services
- `Services/SonarService.cs` — Sonar HTTP calls
- `Services/SyncWorker.cs` — transactionality + worker logic
- `Services/StartupRequeueService.cs` — startup recovery
- `Services/BackgroundTaskQueue.cs` — in-memory queue impl
- `Controllers/ScansController.cs` — enqueue logic and preferred-branch selection
- `Controllers/BranchAdminController.cs` — branch refresh
- `Repositories/*Repository.cs` — DB operations (Project/Scan/Branch)
- `migrations/` — SQL files to run before start

Acceptance criteria for a successful handover
- CI applies migrations and runs tests automatically.
- Dev can run `dotnet run` and: import projects, refresh branches, enqueue jobs, watch worker process them to SUCCESS.
- Admin can view job lifecycle and re-enqueue failures.
- Sonar measures for preferred branch succeed for at least one project in the organization.

How an autonomous agent should proceed (step-by-step)
1. Validate environment (dotnet + DB accessibility) and run migrations.
2. Ensure `Sonar:Token` available and has Browse rights for target projects.
3. Start app and confirm worker & startup requeue logs.
4. Call `POST /api/projectsimport/from-org` with organization; confirm `Branches` table populated.
5. Call `POST /api/scans/sync` with `{}`; confirm `SyncJobs` rows and worker logs process jobs.
6. For any failed jobs: GET `/api/SyncJobs/{id}`, inspect message, either retry via endpoint or run branch refresh and requeue.

This file is optimized for an agent to act: commands, queries, files and decision points are explicit. If you want, I can also produce a ready-to-run GitHub Actions workflow that executes migrations, runs tests and deploys a Docker image to a container registry. Which next automation should I prepare?
