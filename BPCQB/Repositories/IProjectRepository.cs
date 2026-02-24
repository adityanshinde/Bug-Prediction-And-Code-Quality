using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

public interface IProjectRepository
{
    Task<IEnumerable<Project>> GetProjectsAsync();
    Task<int> InsertProjectAsync(Project project, SqlTransaction? tx = null);
    Task<Project?> GetProjectByKeyAsync(string projectKey);
    Task UpdateProjectOrganizationAsync(int projectId, string organization);
    Task UpdateProjectRepoUrlAsync(int projectId, string? repoUrl);
    Task UpdateProjectLastAnalysisDateAsync(int projectId, DateTime lastAnalysis);
}
