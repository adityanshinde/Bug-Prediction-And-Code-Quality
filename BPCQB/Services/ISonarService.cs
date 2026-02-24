using System.Threading.Tasks;

public interface ISonarService
{
    Task<string> GetMeasureComponentRawAsync(string component, string metricKeys, string? branch = null);
    Task<string> GetMeasureHistoryRawAsync(string component, string metrics, string? branch = null, string? from = null, string? to = null);
    Task<string> GetIssuesRawAsync(string componentKeys, string? branch = null, int ps = 100, int p = 1);
    Task<string> GetQualityGateRawAsync(string projectKey, string? branch = null);
    Task<string> GetProjectsByOrganizationRawAsync(string organization, int ps = 500, int p = 1);
    Task<string> GetProjectAnalysesRawAsync(string projectKey, int ps = 1, int p = 1);
    Task<string> GetProjectBranchesRawAsync(string projectKey, int ps = 100, int p = 1);
}
