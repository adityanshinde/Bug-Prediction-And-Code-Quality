-- Migration: create SyncJobs table and stored procedures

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
