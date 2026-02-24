
# 🧩 Bug Prediction & Code Quality Dashboard
# 🔙 Backend Execution Plan (ADO.NET Architecture)
Tech Stack: ASP.NET Core (.NET 8) + ADO.NET + SQL Server + SonarCloud

---

# 1️⃣ PROJECT OBJECTIVE

The backend is an intelligence layer that:

- Pulls analysis data from SonarCloud
- Stores historical scan data
- Calculates custom risk scores
- Supports multiple projects
- Exposes APIs for Angular frontend
- Does NOT directly expose SonarCloud to frontend

---

# 2️⃣ ARCHITECTURE OVERVIEW

System Flow:

GitHub Repo  
→ GitHub Action  
→ SonarCloud  
→ Backend Sync API  
→ SQL Database  
→ Angular Frontend  

Backend Role:

SonarCloud = Analysis Engine  
Backend = Intelligence & Processing Layer  
Database = Historical Storage  
Frontend = Visualization Layer  

---

# 3️⃣ MANDATORY ARCHITECTURE STRUCTURE

Use Layered Architecture:

Controllers  
→ Services  
→ Repositories (ADO.NET)  
→ SQL Server  

No EF Core.  
No Code First.  
No DbContext.  

All DB operations must use ADO.NET with Stored Procedures.

---

# 4️⃣ PROJECT FOLDER STRUCTURE

```

BugPrediction.Backend
│
├── Controllers
├── Services
├── Repositories
├── Models
├── DTOs
├── Infrastructure
│   └── SonarService.cs
├── Helpers
└── Program.cs

```

---

# 5️⃣ DATABASE STRUCTURE (Already Created in SSMS)

Tables Required:

Projects  
Scans  
Metrics  
RiskScores  
QualityGateResults  

All insert and select operations must use Stored Procedures.

---

# 6️⃣ STORED PROCEDURE REQUIREMENTS

Create the following procedures:

sp_InsertProject  
sp_GetProjects  

sp_InsertScan  
sp_UpdateScanStatus  
sp_GetScansByProject  

sp_InsertMetric  
sp_GetMetricsByScan  

sp_InsertRiskScore  
sp_GetRiskByScan  

sp_InsertQualityGate  
sp_GetQualityGateByScan  

All Sync operations must be wrapped inside SQL Transaction.

---

# 7️⃣ SONARCLOUD INTEGRATION

SonarService responsibilities:

- Authenticate using Basic Auth
- Call required Sonar APIs
- Return raw JSON
- Do NOT parse DB logic here

Required Sonar APIs:

/api/measures/component  
/api/issues/search  
/api/qualitygates/project_status  
/api/measures/search_history (optional)

Token must be loaded from secrets.json (not hardcoded).

---

# 8️⃣ SYNC WORKFLOW (CRITICAL LOGIC)

Endpoint:

POST /api/scans/sync

Request:

{
  "projectKey": "...",
  "branch": "main"
}

Execution Steps:

1. Validate project exists in DB
2. Start SQL Transaction
3. Insert new Scan record
4. Call Sonar APIs
5. Parse required metrics
6. Insert Metrics records
7. Insert Quality Gate result
8. Calculate Risk Score
9. Insert RiskScore
10. Update Scan status = SUCCESS
11. Commit Transaction

If any step fails:

- Rollback Transaction
- Update Scan status = FAILED
- Log error
- Return failure response

---

# 9️⃣ RISK CALCULATION ENGINE

Risk Formula:

RiskScore =
(bugs × 5)
+ (vulnerabilities × 10)
+ (code_smells × 2)
+ (coverage < 60 ? 15 : 0)
+ (duplication > 10 ? 10 : 0)

Risk Levels:

0–30 → LOW  
31–60 → MEDIUM  
61+ → HIGH  

Risk logic must be isolated inside RiskService.

---

# 🔟 REQUIRED APIs

Projects:

GET /api/projects  
POST /api/projects  

Scans:

GET /api/scans/{projectId}  
POST /api/scans/sync  

Dashboard:

GET /api/dashboard/{scanId}

Risk:

GET /api/risk/project/{scanId}  

Quality Gate:

GET /api/quality-gate/{scanId}

---

# 1️⃣1️⃣ DASHBOARD RESPONSE STRUCTURE

Dashboard API must return:

- bugs
- vulnerabilities
- codeSmells
- coverage
- duplication
- ncloc
- riskScore
- riskLevel
- qualityGateStatus
- scanDate

Frontend must not call SonarCloud directly.

---

# 1️⃣2️⃣ ERROR HANDLING RULES

- Use try/catch in Services layer
- Do not swallow exceptions
- Log all sync failures
- Never log secrets
- Return proper HTTP status codes

---

# 1️⃣3️⃣ SECURITY RULES

- Sonar token loaded from secrets.json
- secrets.json must be in .gitignore
- Never expose token
- HTTPS only
- No hardcoded credentials

---

# 1️⃣4️⃣ TRANSACTION MANAGEMENT (MANDATORY)

All Sync operations must use:

SqlTransaction

Pattern:

Open connection  
BeginTransaction  
Execute commands  
Commit  

If error → Rollback  

---

# 1️⃣5️⃣ DEVELOPMENT ORDER (EXECUTION ROADMAP)

Phase 1:
Implement Projects module

Phase 2:
Implement SonarService and test raw API call

Phase 3:
Implement Scan Sync logic

Phase 4:
Implement Risk Calculation

Phase 5:
Implement Dashboard API

Phase 6:
Implement Historical Metrics API

Do not start frontend until Dashboard API is complete.

---

# 1️⃣6️⃣ PERFORMANCE RULES

- No SonarCloud call during dashboard load
- Always read from database
- Sync only on manual trigger or scheduled job
- Avoid unnecessary API calls

---

# 1️⃣7️⃣ ACCEPTANCE CRITERIA

Backend is considered complete when:

- Multiple projects supported
- Multiple scans stored
- Risk calculated correctly
- Dashboard API stable
- Quality Gate stored
- No direct Sonar dependency from frontend

---

# 1️⃣8️⃣ FUTURE EXTENSIONS

System must allow:

- Scheduled auto-sync
- Machine learning risk prediction
- Branch-level analytics
- Trend comparison
- QA manual findings comparison

---

# FINAL PRINCIPLE

SonarCloud generates raw analysis.

Backend converts raw data into business intelligence.

Database stores historical insights.

Frontend visualizes intelligence.

This is not a Sonar viewer.
This is a DevOps Risk Intelligence Platform.
```
Now your backend agent has:
✔ Clear architecture
✔ Clear workflow
✔ Clear DB plan
✔ Clear execution order
✔ Clear security model
✔ Clear risk logic
