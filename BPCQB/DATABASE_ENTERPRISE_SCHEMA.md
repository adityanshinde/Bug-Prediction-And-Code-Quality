
# 🗄 ENTERPRISE DATABASE SCHEMA

For: Bug Prediction & Code Quality Dashboard

---

## 🟢 1️⃣ Create Database

```sql
CREATE DATABASE BugPredictionDB;
GO

USE BugPredictionDB;
GO
```

---

# 🟢 2️⃣ Projects Table

```sql
CREATE TABLE Projects (
    ProjectId INT IDENTITY(1,1) PRIMARY KEY,
    ProjectKey NVARCHAR(200) NOT NULL UNIQUE,
    Name NVARCHAR(200) NOT NULL,
    RepoUrl NVARCHAR(500) NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    UpdatedAt DATETIME2 NULL
);
```

---

# 🟢 3️⃣ Scans Table

```sql
CREATE TABLE Scans (
    ScanId INT IDENTITY(1,1) PRIMARY KEY,
    ProjectId INT NOT NULL,
    Branch NVARCHAR(100) NOT NULL,
    SonarAnalysisId NVARCHAR(200) NULL,
    ScanDate DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    Status NVARCHAR(50) NOT NULL, -- SUCCESS / FAILED / IN_PROGRESS
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),

    CONSTRAINT FK_Scans_Projects
        FOREIGN KEY (ProjectId)
        REFERENCES Projects(ProjectId)
);
```

Index:

```sql
CREATE INDEX IX_Scans_ProjectId
ON Scans(ProjectId);
```

---

# 🟢 4️⃣ MetricDefinitions Table (Enterprise Normalization)

Instead of storing metric name repeatedly, we normalize.

```sql
CREATE TABLE MetricDefinitions (
    MetricDefinitionId INT IDENTITY(1,1) PRIMARY KEY,
    MetricKey NVARCHAR(100) NOT NULL UNIQUE,
    DisplayName NVARCHAR(200) NOT NULL,
    Description NVARCHAR(500) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);
```

Insert default metrics:

```sql
INSERT INTO MetricDefinitions (MetricKey, DisplayName)
VALUES
('bugs','Bugs'),
('vulnerabilities','Vulnerabilities'),
('code_smells','Code Smells'),
('coverage','Coverage'),
('duplicated_lines_density','Duplication %'),
('ncloc','Lines of Code'),
('complexity','Complexity'),
('cognitive_complexity','Cognitive Complexity'),
('reliability_rating','Reliability Rating'),
('security_rating','Security Rating'),
('sqale_rating','Maintainability Rating');
```

---

# 🟢 5️⃣ ScanMetrics Table

```sql
CREATE TABLE ScanMetrics (
    ScanMetricId INT IDENTITY(1,1) PRIMARY KEY,
    ScanId INT NOT NULL,
    MetricDefinitionId INT NOT NULL,
    MetricValue FLOAT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),

    CONSTRAINT FK_ScanMetrics_Scans
        FOREIGN KEY (ScanId)
        REFERENCES Scans(ScanId),

    CONSTRAINT FK_ScanMetrics_MetricDefinitions
        FOREIGN KEY (MetricDefinitionId)
        REFERENCES MetricDefinitions(MetricDefinitionId)
);
```

Indexes:

```sql
CREATE INDEX IX_ScanMetrics_ScanId
ON ScanMetrics(ScanId);

CREATE INDEX IX_ScanMetrics_MetricDefinitionId
ON ScanMetrics(MetricDefinitionId);
```

---

# 🟢 6️⃣ RiskScores Table

```sql
CREATE TABLE RiskScores (
    RiskScoreId INT IDENTITY(1,1) PRIMARY KEY,
    ScanId INT NOT NULL UNIQUE,
    RiskScore INT NOT NULL,
    RiskLevel NVARCHAR(50) NOT NULL, -- LOW / MEDIUM / HIGH
    CalculatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),

    CONSTRAINT FK_RiskScores_Scans
        FOREIGN KEY (ScanId)
        REFERENCES Scans(ScanId)
);
```

---

# 🟢 7️⃣ QualityGateResults Table

```sql
CREATE TABLE QualityGateResults (
    QualityGateId INT IDENTITY(1,1) PRIMARY KEY,
    ScanId INT NOT NULL UNIQUE,
    Status NVARCHAR(50) NOT NULL, -- OK / WARN / ERROR / NONE
    IgnoredConditions BIT NOT NULL DEFAULT 0,
    RawJson NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),

    CONSTRAINT FK_QualityGate_Scans
        FOREIGN KEY (ScanId)
        REFERENCES Scans(ScanId)
);
```

---

# 🟢 8️⃣ IssueSnapshots Table (For QA & Risk Deep Analysis)

```sql
CREATE TABLE IssueSnapshots (
    IssueSnapshotId INT IDENTITY(1,1) PRIMARY KEY,
    ScanId INT NOT NULL,
    IssueKey NVARCHAR(200) NOT NULL,
    Severity NVARCHAR(50) NOT NULL,
    IssueType NVARCHAR(100) NOT NULL,
    Component NVARCHAR(500) NULL,
    Message NVARCHAR(MAX) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),

    CONSTRAINT FK_IssueSnapshots_Scans
        FOREIGN KEY (ScanId)
        REFERENCES Scans(ScanId)
);
```

Index:

```sql
CREATE INDEX IX_IssueSnapshots_ScanId
ON IssueSnapshots(ScanId);
```

---

# 🏗 FINAL DATABASE STRUCTURE

```
Projects
   ↓
Scans
   ↓
ScanMetrics → MetricDefinitions
   ↓
RiskScores
   ↓
QualityGateResults
   ↓
IssueSnapshots
```

---

# 🧠 WHY THIS IS ENTERPRISE LEVEL

✔ No duplicate metric names
✔ Clean foreign keys
✔ Index optimized
✔ Historical scan support
✔ Multi-project ready
✔ Future ML ready
✔ QA comparison ready

---
# 🗄 STORED PROCEDURE PACK

For: Bug Prediction & Code Quality Dashboard
Database: `BPCQB`

---

```sql
USE BPCQB;
GO
```

---

# 🟢 1️⃣ PROJECT PROCEDURES

---

## Insert Project

```sql
CREATE OR ALTER PROCEDURE sp_InsertProject
    @ProjectKey NVARCHAR(200),
    @Name NVARCHAR(200),
    @RepoUrl NVARCHAR(500)
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO Projects (ProjectKey, Name, RepoUrl)
    VALUES (@ProjectKey, @Name, @RepoUrl);

    SELECT SCOPE_IDENTITY() AS ProjectId;
END
GO
```

---

## Get All Projects

```sql
CREATE OR ALTER PROCEDURE sp_GetProjects
AS
BEGIN
    SET NOCOUNT ON;

    SELECT *
    FROM Projects
    WHERE IsActive = 1
    ORDER BY CreatedAt DESC;
END
GO
```

---

# 🟢 2️⃣ SCAN PROCEDURES

---

## Insert Scan (Start Sync)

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

---

## Update Scan Status

```sql
CREATE OR ALTER PROCEDURE sp_UpdateScanStatus
    @ScanId INT,
    @Status NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE Scans
    SET Status = @Status
    WHERE ScanId = @ScanId;
END
GO
```

---

## Get Scans By Project

```sql
CREATE OR ALTER PROCEDURE sp_GetScansByProject
    @ProjectId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT *
    FROM Scans
    WHERE ProjectId = @ProjectId
    ORDER BY ScanDate DESC;
END
GO
```

---

# 🟢 3️⃣ METRIC PROCEDURES

---

## Insert Metric

```sql
CREATE OR ALTER PROCEDURE sp_InsertScanMetric
    @ScanId INT,
    @MetricKey NVARCHAR(100),
    @MetricValue FLOAT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @MetricDefinitionId INT;

    SELECT @MetricDefinitionId = MetricDefinitionId
    FROM MetricDefinitions
    WHERE MetricKey = @MetricKey;

    INSERT INTO ScanMetrics (ScanId, MetricDefinitionId, MetricValue)
    VALUES (@ScanId, @MetricDefinitionId, @MetricValue);
END
GO
```

---

## Get Metrics By Scan

```sql
CREATE OR ALTER PROCEDURE sp_GetMetricsByScan
    @ScanId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT 
        md.MetricKey,
        md.DisplayName,
        sm.MetricValue
    FROM ScanMetrics sm
    INNER JOIN MetricDefinitions md
        ON sm.MetricDefinitionId = md.MetricDefinitionId
    WHERE sm.ScanId = @ScanId;
END
GO
```

---

# 🟢 4️⃣ RISK PROCEDURES

---

## Insert Risk Score

```sql
CREATE OR ALTER PROCEDURE sp_InsertRiskScore
    @ScanId INT,
    @RiskScore INT,
    @RiskLevel NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO RiskScores (ScanId, RiskScore, RiskLevel)
    VALUES (@ScanId, @RiskScore, @RiskLevel);
END
GO
```

---

## Get Risk By Scan

```sql
CREATE OR ALTER PROCEDURE sp_GetRiskByScan
    @ScanId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT *
    FROM RiskScores
    WHERE ScanId = @ScanId;
END
GO
```

---

# 🟢 5️⃣ QUALITY GATE PROCEDURES

---

## Insert Quality Gate

```sql
CREATE OR ALTER PROCEDURE sp_InsertQualityGate
    @ScanId INT,
    @Status NVARCHAR(50),
    @IgnoredConditions BIT,
    @RawJson NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO QualityGateResults (ScanId, Status, IgnoredConditions, RawJson)
    VALUES (@ScanId, @Status, @IgnoredConditions, @RawJson);
END
GO
```

---

## Get Quality Gate By Scan

```sql
CREATE OR ALTER PROCEDURE sp_GetQualityGateByScan
    @ScanId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT *
    FROM QualityGateResults
    WHERE ScanId = @ScanId;
END
GO
```

---

# 🟢 6️⃣ ISSUE SNAPSHOT PROCEDURES

---

## Insert Issue Snapshot

```sql
CREATE OR ALTER PROCEDURE sp_InsertIssueSnapshot
    @ScanId INT,
    @IssueKey NVARCHAR(200),
    @Severity NVARCHAR(50),
    @IssueType NVARCHAR(100),
    @Component NVARCHAR(500),
    @Message NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO IssueSnapshots
    (ScanId, IssueKey, Severity, IssueType, Component, Message)
    VALUES
    (@ScanId, @IssueKey, @Severity, @IssueType, @Component, @Message);
END
GO
```

---

## Get Issues By Scan

```sql
CREATE OR ALTER PROCEDURE sp_GetIssuesByScan
    @ScanId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT *
    FROM IssueSnapshots
    WHERE ScanId = @ScanId;
END
GO
```

---

# 🟢 7️⃣ DASHBOARD AGGREGATED PROCEDURE

Optional but powerful.

```sql
CREATE OR ALTER PROCEDURE sp_GetDashboardData
    @ScanId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT 
        md.MetricKey,
        sm.MetricValue
    FROM ScanMetrics sm
    INNER JOIN MetricDefinitions md
        ON sm.MetricDefinitionId = md.MetricDefinitionId
    WHERE sm.ScanId = @ScanId;

    SELECT *
    FROM RiskScores
    WHERE ScanId = @ScanId;

    SELECT *
    FROM QualityGateResults
    WHERE ScanId = @ScanId;
END
GO
```

---

# 🧠 TRANSACTION USAGE (Backend Responsibility)

In ADO.NET Sync Flow:

```
BEGIN TRANSACTION
  sp_InsertScan
  sp_InsertScanMetric (multiple times)
  sp_InsertRiskScore
  sp_InsertQualityGate
COMMIT

IF ERROR → ROLLBACK
```

Do NOT use transaction inside SP.
Control transaction from backend.

---

# 🏆 FINAL RESULT

You now have:

✔ Enterprise DB schema
✔ Normalized metrics
✔ Multi-project ready
✔ Historical scans
✔ Issue snapshots
✔ Risk scoring support
✔ Dashboard aggregation support
✔ ADO.NET compatible
✔ Transaction safe

---


