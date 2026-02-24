using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

public class ProjectRepository : IProjectRepository
{
    private readonly AdoHelper _ado;
    private readonly ILogger<ProjectRepository> _logger;

    public ProjectRepository(AdoHelper ado, ILogger<ProjectRepository> logger)
    {
        _ado = ado;
        _logger = logger;
    }

    public async Task<IEnumerable<Project>> GetProjectsAsync()
    {
        var list = new List<Project>();
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_GetProjects");
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Project
            {
                ProjectId = reader.GetInt32(reader.GetOrdinal("ProjectId")),
                ProjectKey = reader.GetString(reader.GetOrdinal("ProjectKey")),
                Name = reader.GetString(reader.GetOrdinal("Name")),
                RepoUrl = reader.IsDBNull(reader.GetOrdinal("RepoUrl")) ? null : reader.GetString(reader.GetOrdinal("RepoUrl")),
                Organization = reader.IsDBNull(reader.GetOrdinal("Organization")) ? null : reader.GetString(reader.GetOrdinal("Organization")),
                LastAnalysisDate = reader.IsDBNull(reader.GetOrdinal("LastAnalysisDate")) ? null : reader.GetDateTime(reader.GetOrdinal("LastAnalysisDate")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
            });
        }
        return list;
    }

    public async Task<Project?> GetProjectByKeyAsync(string projectKey)
    {
        var projects = await GetProjectsAsync();
        return projects.FirstOrDefault(p => p.ProjectKey == projectKey);
    }

    public async Task<int> InsertProjectAsync(Project project, SqlTransaction? tx = null)
    {
        // Assume stored procedure `sp_InsertProject` is updated to accept @Organization and @LastAnalysisDate.
        if (tx != null)
        {
            using var cmd = tx.Connection!.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "sp_InsertProject";
            cmd.Transaction = tx;

            cmd.Parameters.Add(new SqlParameter("@ProjectKey", SqlDbType.NVarChar, 200) { Value = project.ProjectKey });
            cmd.Parameters.Add(new SqlParameter("@Name", SqlDbType.NVarChar, 200) { Value = project.Name });
            cmd.Parameters.Add(new SqlParameter("@RepoUrl", SqlDbType.NVarChar, 500) { Value = (object?)project.RepoUrl ?? DBNull.Value });
            cmd.Parameters.Add(new SqlParameter("@Organization", SqlDbType.NVarChar, 200) { Value = (object?)project.Organization ?? DBNull.Value });
            cmd.Parameters.Add(new SqlParameter("@LastAnalysisDate", SqlDbType.DateTime2) { Value = (object?)project.LastAnalysisDate ?? DBNull.Value });

            var result = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(result);
        }
        else
        {
            using var conn = _ado.GetConnection();
            await conn.OpenAsync();
            using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_InsertProject");
            cmd.Parameters.AddWithValue("@ProjectKey", project.ProjectKey);
            cmd.Parameters.AddWithValue("@Name", project.Name);
            cmd.Parameters.AddWithValue("@RepoUrl", project.RepoUrl ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@Organization", project.Organization ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@LastAnalysisDate", project.LastAnalysisDate ?? (object)DBNull.Value);

            var result = await cmd.ExecuteScalarAsync();
            return Convert.ToInt32(result);
        }
    }

    public async Task UpdateProjectOrganizationAsync(int projectId, string organization)
    {
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandType = CommandType.Text;
        cmd.CommandText = "UPDATE Projects SET Organization = @Organization WHERE ProjectId = @ProjectId";
        cmd.Parameters.AddWithValue("@Organization", organization ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@ProjectId", projectId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task UpdateProjectRepoUrlAsync(int projectId, string? repoUrl)
    {
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandType = CommandType.Text;
        cmd.CommandText = "UPDATE Projects SET RepoUrl = @RepoUrl WHERE ProjectId = @ProjectId";
        cmd.Parameters.AddWithValue("@RepoUrl", repoUrl ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@ProjectId", projectId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task UpdateProjectLastAnalysisDateAsync(int projectId, DateTime lastAnalysis)
    {
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandType = CommandType.Text;
        cmd.CommandText = "UPDATE Projects SET LastAnalysisDate = @LastAnalysisDate WHERE ProjectId = @ProjectId";
        cmd.Parameters.AddWithValue("@LastAnalysisDate", lastAnalysis);
        cmd.Parameters.AddWithValue("@ProjectId", projectId);
        await cmd.ExecuteNonQueryAsync();
    }
}
