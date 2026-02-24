-- Migration: create Branches table and related stored procedures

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
