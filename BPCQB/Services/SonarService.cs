using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Configuration;

public class SonarService : ISonarService
{
    private readonly HttpClient _client;
    private readonly IConfiguration _config;

    public SonarService(HttpClient client, IConfiguration config)
    {
        _client = client;
        _config = config;

        var token = _config["Sonar:Token"];
        if (!string.IsNullOrEmpty(token))
        {
            var auth = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{token}:") );
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", auth);
        }
    }

    private async Task<string> GetStringAsyncFromRelativePath(string relativePath)
    {
        var baseAddr = _client.BaseAddress ?? new Uri("https://sonarcloud.io/");

        // Avoid duplicating 'api' segment if base address already contains it
        var rel = relativePath;
        try
        {
            var basePath = baseAddr.AbsolutePath?.TrimEnd('/') ?? string.Empty;
            if (!string.IsNullOrEmpty(basePath) && basePath.EndsWith("/api", System.StringComparison.OrdinalIgnoreCase))
            {
                if (rel.StartsWith("api/", System.StringComparison.OrdinalIgnoreCase))
                {
                    rel = rel.Substring(4);
                }
                else if (rel.StartsWith("/api/", System.StringComparison.OrdinalIgnoreCase))
                {
                    rel = rel.Substring(5);
                }
            }

            // Ensure no leading slash to use Uri(base, relative)
            if (rel.StartsWith("/")) rel = rel.Substring(1);

            var full = new Uri(baseAddr, rel);
            var res = await _client.GetAsync(full);

            if (!res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadAsStringAsync();
                throw new HttpRequestException($"Sonar request failed: {res.StatusCode} for {full}. Response: {body}");
            }

            return await res.Content.ReadAsStringAsync();
        }
        catch (Exception ex) when (!(ex is HttpRequestException))
        {
            throw new HttpRequestException($"Failed to call Sonar at base '{baseAddr}' with relative path '{relativePath}': {ex.Message}", ex);
        }
    }

    public Task<string> GetMeasureComponentRawAsync(string component, string metricKeys, string? branch = null)
    {
        var url = $"api/measures/component?component={Uri.EscapeDataString(component)}&metricKeys={Uri.EscapeDataString(metricKeys)}";
        if (!string.IsNullOrEmpty(branch)) url += $"&branch={Uri.EscapeDataString(branch)}";
        return GetStringAsyncFromRelativePath(url);
    }

    public Task<string> GetMeasureHistoryRawAsync(string component, string metrics, string? branch = null, string? from = null, string? to = null)
    {
        var url = $"api/measures/search_history?component={Uri.EscapeDataString(component)}&metrics={Uri.EscapeDataString(metrics)}";
        if (!string.IsNullOrEmpty(branch)) url += $"&branch={Uri.EscapeDataString(branch)}";
        if (!string.IsNullOrEmpty(from)) url += $"&from={Uri.EscapeDataString(from)}";
        if (!string.IsNullOrEmpty(to)) url += $"&to={Uri.EscapeDataString(to)}";
        return GetStringAsyncFromRelativePath(url);
    }

    public Task<string> GetIssuesRawAsync(string componentKeys, string? branch = null, int ps = 100, int p = 1)
    {
        var url = $"api/issues/search?componentKeys={Uri.EscapeDataString(componentKeys)}&ps={ps}&p={p}";
        if (!string.IsNullOrEmpty(branch)) url += $"&branch={Uri.EscapeDataString(branch)}";
        return GetStringAsyncFromRelativePath(url);
    }

    public Task<string> GetQualityGateRawAsync(string projectKey, string? branch = null)
    {
        var url = $"api/qualitygates/project_status?projectKey={Uri.EscapeDataString(projectKey)}";
        if (!string.IsNullOrEmpty(branch)) url += $"&branch={Uri.EscapeDataString(branch)}";
        return GetStringAsyncFromRelativePath(url);
    }

    public Task<string> GetProjectsByOrganizationRawAsync(string organization, int ps = 500, int p = 1)
    {
        // Use components/search which is generally accessible and includes organization, key, name and lastAnalysisDate
        var url = $"api/components/search?organization={Uri.EscapeDataString(organization)}&ps={ps}&p={p}&qualifiers=TRK";
        return GetStringAsyncFromRelativePath(url);
    }

    public Task<string> GetProjectAnalysesRawAsync(string projectKey, int ps = 1, int p = 1)
    {
        var url = $"api/project_analyses/search?project={Uri.EscapeDataString(projectKey)}&ps={ps}&p={p}";
        return GetStringAsyncFromRelativePath(url);
    }

    public Task<string> GetProjectBranchesRawAsync(string projectKey, int ps = 100, int p = 1)
    {
        var url = $"api/project_branches/list?project={Uri.EscapeDataString(projectKey)}&ps={ps}&p={p}";
        return GetStringAsyncFromRelativePath(url);
    }
}
