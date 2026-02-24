

# 🧩 Bug Prediction & Code Quality Dashboard

# 🔙 Backend Development Master Guide

**Tech Stack: ASP.NET Core (.NET 8) + SQL Server + SonarCloud**

---

# 1️⃣ PROJECT PURPOSE

This backend acts as an **intelligence layer** on top of SonarCloud.

It must:

* Integrate with SonarCloud APIs
* Store historical scan data
* Calculate custom risk scores
* Compare QA findings
* Expose REST APIs to Angular frontend
* Support multi-project analysis

It must NOT:

* Call SonarCloud on every frontend request
* Expose Sonar token
* Contain UI logic

---

# 2️⃣ SYSTEM ARCHITECTURE

```
GitHub Repo
   ↓
GitHub Action
   ↓
SonarCloud
   ↓
Backend Sync Service
   ↓
SQL Database
   ↓
Frontend (Angular)
```

---

# 3️⃣ BACKEND ARCHITECTURE (MANDATORY)

Use Clean Architecture principles:

```
Controllers → Application → Domain → Infrastructure → Persistence
```

Rules:

* No business logic in controllers
* No DB calls inside controllers
* All SonarCloud calls via SonarService
* Risk calculation isolated in RiskService
* Sync process atomic and transactional

---

# 4️⃣ PROJECT STRUCTURE

```
BugPrediction.Backend
│
├── Controllers
├── Application
│   ├── Services
│   ├── DTOs
│
├── Domain
│   ├── Entities
│
├── Infrastructure
│   ├── External (SonarService)
│
├── Persistence
│   ├── AppDbContext
│
└── Program.cs
```

---

# 5️⃣ DATABASE DESIGN

## Projects

| Column     | Type     |
| ---------- | -------- |
| ProjectId  | INT PK   |
| ProjectKey | NVARCHAR |
| Name       | NVARCHAR |
| RepoUrl    | NVARCHAR |
| CreatedAt  | DATETIME |

---

## Scans

| Column    | Type     |
| --------- | -------- |
| ScanId    | INT PK   |
| ProjectId | FK       |
| Branch    | NVARCHAR |
| ScanDate  | DATETIME |
| Status    | NVARCHAR |

---

## Metrics

| Column    | Type     |
| --------- | -------- |
| MetricId  | INT PK   |
| ScanId    | FK       |
| MetricKey | NVARCHAR |
| Value     | FLOAT    |

---

## RiskScores

| Column    | Type     |
| --------- | -------- |
| RiskId    | INT PK   |
| ScanId    | FK       |
| Score     | INT      |
| RiskLevel | NVARCHAR |

---

## QualityGateResults

| Column           | Type          |
| ---------------- | ------------- |
| GateId           | INT PK        |
| ScanId           | FK            |
| Status           | NVARCHAR      |
| FailedConditions | NVARCHAR(MAX) |

---

# 6️⃣ SONARCLOUD INTEGRATION

## Required APIs

```
GET /api/measures/component
GET /api/issues/search
GET /api/qualitygates/project_status
GET /api/measures/search_history (optional)
```

---

## Authentication

Use Basic Auth:

```
Username = SONAR_TOKEN 
Password = empty
```

Token must be:

* Stored in environment variable
* Never committed
* Never logged

# 🔐 SonarCloud Token File-Based Configuration (Development Mode)

## Purpose

For this project, the SonarCloud token will be stored in a local configuration file  
instead of using system environment variables.

This approach is allowed because:

- The repository is private
- The token file will NOT be committed
- The file will be excluded via `.gitignore`

This method is intended for development use only.

---

# 📁 Step 1 — Create Local Secrets File

Create a file in the project root:

```

secrets.json

````

Example structure:

```json
{
  "Sonar": {
    "Token": "PASTE_YOUR_SONAR_TOKEN_HERE"
  }
}
````

Do NOT commit this file.

---

# 🚫 Step 2 — Add to .gitignore

Open `.gitignore` and add:

```
secrets.json
```

This ensures:

* The file is never pushed to GitHub
* The token is never exposed
* The file remains local only

---

# ⚙ Step 3 — Configure Backend to Load File

In `Program.cs`, add:

```csharp
builder.Configuration
    .AddJsonFile("secrets.json", optional: true, reloadOnChange: true);
```

This allows the application to read the token from the local file.

---

# 🔎 Step 4 — Access Token in SonarService

Inside `SonarService`:

```csharp
var token = _config["Sonar:Token"];

if (string.IsNullOrEmpty(token))
{
    throw new Exception("Sonar token is not configured.");
}
```

The token must be used only for generating the Basic Authentication header.

---

# 🔒 Security Rules

The Sonar token must NEVER be:

* Hardcoded in source code
* Stored in appsettings.json
* Logged to console
* Returned in API responses
* Printed in debugging logs
---
# 🔄 Final Principle

Secrets must be:

Local → Ignored by Git → Loaded at Runtime → Never Exposed

---

# 7️⃣ SYNC WORKFLOW (CRITICAL)

When `POST /api/scans/sync` is called:

1. Validate projectKey exists
2. Create new Scan record
3. Call SonarCloud APIs
4. Parse metrics
5. Insert metrics into DB
6. Insert QualityGate result
7. Calculate Risk Score
8. Insert RiskScore
9. Mark Scan as SUCCESS
10. Return summary

If failure:

* Mark Scan as FAILED
* Log error
* Do not crash app

---

# 8️⃣ RISK CALCULATION LOGIC

Formula:

```
Risk =
(bugs × 5)
+ (vulnerabilities × 10)
+ (code_smells × 2)
+ (coverage < 60 ? 15 : 0)
+ (duplication > 10 ? 10 : 0)
```

Risk Levels:

| Score | Level  |
| ----- | ------ |
| 0–30  | LOW    |
| 31–60 | MEDIUM |
| 61+   | HIGH   |

Must be configurable in future.

---

# 9️⃣ API CONTRACTS

## Projects

```
GET /api/projects
POST /api/projects
```

---

## Scans

```
GET /api/scans/{projectId}
POST /api/scans/sync
```

---

## Dashboard

```
GET /api/dashboard/{scanId}
```

Return:

* bugs
* vulnerabilities
* codeSmells
* coverage
* duplication
* ncloc
* riskScore
* riskLevel
* qualityGateStatus

---

## Risk

```
GET /api/risk/project/{scanId}
GET /api/risk/modules/{scanId}
```

---

## Quality Gate

```
GET /api/quality-gate/{scanId}
```

---

# 🔟 DEVELOPMENT GUIDELINES

### Code Quality

* Use async/await everywhere
* Use dependency injection
* No hardcoded URLs
* No hardcoded tokens

---

### Error Handling

* Global exception middleware
* Return proper HTTP codes
* Log errors via ILogger

---

### Logging

Log:

* Sync start
* Sync end
* Sonar API failures
* Risk calculation

Never log:

* Token
* Secrets

---

### Security

* Token from environment variable
* No public exposure
* HTTPS only

---

# 1️⃣1️⃣ PERFORMANCE RULES

* Never call SonarCloud from frontend
* Never fetch SonarCloud per dashboard load
* Only sync on:

  * Manual trigger
  * Scheduled job
  * CI webhook

---

# 1️⃣2️⃣ MULTI-PROJECT SUPPORT

System must support:

* Multiple projects
* Multiple scans per project
* Historical trend
* Independent risk scoring

---

# 1️⃣3️⃣ CI/CD FOR BACKEND

Pipeline stages:

1. Restore
2. Build
3. Test
4. Sonar scan (optional)
5. Publish

Quality gate must block merge.

---

# 1️⃣4️⃣ FUTURE EXTENSIBILITY

Design must allow:

* ML risk prediction
* Trend analytics
* Branch-level analysis
* User authentication
* Scheduled auto-sync

---

# 1️⃣5️⃣ TESTING REQUIREMENTS

Unit tests for:

* Risk calculation
* Metric parsing
* Sync validation

Integration tests for:

* Sonar API parsing
* DB persistence

---

# 1️⃣6️⃣ FAILURE SCENARIOS TO HANDLE

* SonarCloud down
* Invalid projectKey
* Invalid branch
* Token expired
* API rate limit

System must degrade gracefully.

---

# 1️⃣7️⃣ ACCEPTANCE CRITERIA

Backend complete when:

* Sync works for all projects
* Metrics stored correctly
* Risk calculated correctly
* Dashboard API working
* Multi-project supported
* No direct Sonar calls from frontend

---

# 1️⃣8️⃣ IMPORTANT DESIGN PRINCIPLES

SonarCloud = Analysis Engine
Backend = Intelligence Layer
Database = Historical Store
Frontend = Visualization Layer

---

# 🎯 FINAL GOAL

Build a scalable:

> Multi-Project DevOps Risk Intelligence System

Not just a SonarCloud viewer.

---

If you want next, I can generate:

* Full ER diagram
* Sequence diagram
* Backend code skeleton template
* Production-ready SonarService implementation
* Scheduler design for auto-sync

Tell me what you need next 👍
