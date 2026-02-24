This project uses a database that was created manually using the provided SQL schema files.
If you need to add the new `Organization` column to `Projects`, run the following SQL against your `BPCQB` database:

ALTER TABLE Projects
ADD Organization NVARCHAR(200) NULL;

You may also want to update `sp_InsertProject` stored procedure to accept `@Organization` parameter and insert it:

CREATE OR ALTER PROCEDURE sp_InsertProject
    @ProjectKey NVARCHAR(200),
    @Name NVARCHAR(200),
    @RepoUrl NVARCHAR(500),
    @Organization NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO Projects (ProjectKey, Name, RepoUrl, Organization)
    VALUES (@ProjectKey, @Name, @RepoUrl, @Organization);

    SELECT SCOPE_IDENTITY() AS ProjectId;
END
GO
