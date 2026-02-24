use BPCQB;
select * from Projects;
--delete from Projects;
--DBCC CHECKIDENT ('Projects', RESEED, 0);
CREATE TABLE Projects (
    ProjectId INT IDENTITY(1,1) PRIMARY KEY,
    ProjectKey NVARCHAR(200) NOT NULL UNIQUE,
    Name NVARCHAR(200) NOT NULL,
    RepoUrl NVARCHAR(500) NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    UpdatedAt DATETIME2 NULL
);

ALTER TABLE Projects
ADD Organization NVARCHAR(200) NULL;
ALTER TABLE Projects
ADD LastAnalysisDate DATETIME2 NULL;

select * from Scans;
CREATE TABLE Scans (
    ScanId INT IDENTITY(1,1) PRIMARY KEY,
    ProjectId INT NOT NULL,
    Branch NVARCHAR(100) NOT NULL,
    SonarAnalysisId NVARCHAR(200) NULL,
    ScanDate DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    Status NVARCHAR(50) NOT NULL, -- SUCCESS / FAILED / IN_PROGRESS
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    Commit NVARCHAR(200) NULL,
    ReportUrl NVARCHAR(500) NULL,

    CONSTRAINT FK_Scans_Projects
        FOREIGN KEY (ProjectId)
        REFERENCES Projects(ProjectId)
);


CREATE INDEX IX_Scans_ProjectId
ON Scans(ProjectId);

CREATE TABLE MetricDefinitions (
    MetricDefinitionId INT IDENTITY(1,1) PRIMARY KEY,
    MetricKey NVARCHAR(100) NOT NULL UNIQUE,
    DisplayName NVARCHAR(200) NOT NULL,
    Description NVARCHAR(500) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);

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
select * from ScanMetrics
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

CREATE INDEX IX_ScanMetrics_ScanId
ON ScanMetrics(ScanId);

CREATE INDEX IX_ScanMetrics_MetricDefinitionId
ON ScanMetrics(MetricDefinitionId);
select * from RiskScores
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
select * from QualityGateResults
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

CREATE INDEX IX_IssueSnapshots_ScanId
ON IssueSnapshots(ScanId);


/*****
STORED PROCEDURES
*****/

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

CREATE OR ALTER PROCEDURE sp_GetScansByProject
    @ProjectId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        ScanId,
        ProjectId,
        Branch,
        SonarAnalysisId,
        ScanDate,
        Status,
        CreatedAt,
        Commit,
        ReportUrl
    FROM Scans
    WHERE ProjectId = @ProjectId
    ORDER BY ScanDate DESC;
END
GO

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

/******
Sync Jobs table and SP
******/
CREATE TABLE SyncJobs (
    JobId INT IDENTITY(1,1) PRIMARY KEY,
    ProjectKey NVARCHAR(200) NULL,
    Branch NVARCHAR(100) NULL,
    Status NVARCHAR(50) NOT NULL DEFAULT 'PENDING', -- PENDING / IN_PROGRESS / SUCCESS / FAILED
    EnqueuedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    StartedAt DATETIME2 NULL,
    CompletedAt DATETIME2 NULL,
    Message NVARCHAR(MAX) NULL
);
GO

CREATE OR ALTER PROCEDURE sp_InsertSyncJob
    @ProjectKey NVARCHAR(200) = NULL,
    @Branch NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO SyncJobs (ProjectKey, Branch)
    VALUES (@ProjectKey, @Branch);
    SELECT SCOPE_IDENTITY() AS JobId;
END
GO

CREATE OR ALTER PROCEDURE sp_UpdateSyncJobStatus
    @JobId INT,
    @Status NVARCHAR(50),
    @StartedAt DATETIME2 = NULL,
    @CompletedAt DATETIME2 = NULL,
    @Message NVARCHAR(MAX) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE SyncJobs
    SET Status = @Status,
        StartedAt = COALESCE(@StartedAt, StartedAt),
        CompletedAt = COALESCE(@CompletedAt, CompletedAt),
        Message = COALESCE(@Message, Message)
    WHERE JobId = @JobId;
END
GO

CREATE OR ALTER PROCEDURE sp_GetSyncJobById
    @JobId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM SyncJobs WHERE JobId = @JobId;
END
GO

CREATE OR ALTER PROCEDURE sp_GetRecentSyncJobs
    @Top INT = 50
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP(@Top) *
    FROM SyncJobs
    ORDER BY EnqueuedAt DESC;
END
GO

/***
Branch save and list table and sp
**/
select * from Branches
CREATE TABLE Branches (
    BranchId INT IDENTITY(1,1) PRIMARY KEY,
    ProjectId INT NOT NULL,
    Name NVARCHAR(200) NOT NULL,
    IsMain BIT NOT NULL DEFAULT 0,
    Type NVARCHAR(50) NULL,
    AnalysisDate DATETIME2 NULL,
    BranchUuid NVARCHAR(200) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),

    CONSTRAINT FK_Branches_Projects FOREIGN KEY (ProjectId) REFERENCES Projects(ProjectId)
);
GO

CREATE OR ALTER PROCEDURE sp_DeleteBranchesByProject
    @ProjectId INT
AS
BEGIN
    SET NOCOUNT ON;
    DELETE FROM Branches WHERE ProjectId = @ProjectId;
END
GO

CREATE OR ALTER PROCEDURE sp_InsertBranch
    @ProjectId INT,
    @Name NVARCHAR(200),
    @IsMain BIT,
    @Type NVARCHAR(50) = NULL,
    @AnalysisDate DATETIME2 = NULL,
    @BranchUuid NVARCHAR(200) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO Branches (ProjectId, Name, IsMain, Type, AnalysisDate, BranchUuid)
    VALUES (@ProjectId, @Name, @IsMain, @Type, @AnalysisDate, @BranchUuid);
    SELECT SCOPE_IDENTITY() AS BranchId;
END
GO

CREATE OR ALTER PROCEDURE sp_GetBranchesByProject
    @ProjectId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM Branches WHERE ProjectId = @ProjectId ORDER BY IsMain DESC, AnalysisDate DESC, Name;
END
GO
