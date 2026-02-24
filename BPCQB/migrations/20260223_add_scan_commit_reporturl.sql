-- Migration: Add Commit and ReportUrl columns to Scans and update sp_GetScansByProject
-- Date: 2026-02-23
-- Run this script against your BPCQB (or target) database.

SET NOCOUNT ON;

BEGIN TRANSACTION;

-- Add Commit column if missing
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE Name = 'Commit'
      AND Object_ID = OBJECT_ID('dbo.Scans')
)
BEGIN
    ALTER TABLE dbo.Scans
    ADD Commit NVARCHAR(200) NULL;
END

-- Add ReportUrl column if missing
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE Name = 'ReportUrl'
      AND Object_ID = OBJECT_ID('dbo.Scans')
)
BEGIN
    ALTER TABLE dbo.Scans
    ADD ReportUrl NVARCHAR(500) NULL;
END

-- Update stored procedure to explicitly return the new columns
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
    FROM dbo.Scans
    WHERE ProjectId = @ProjectId
    ORDER BY ScanDate DESC;
END
GO

COMMIT TRANSACTION;

-- Verification queries (optional):
-- SELECT TOP(5) ScanId, ScanDate, Commit, ReportUrl FROM dbo.Scans ORDER BY ScanDate DESC;
-- EXEC sp_GetScansByProject @ProjectId = 1;
