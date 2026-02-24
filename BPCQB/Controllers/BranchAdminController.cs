using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using System.Globalization;

[ApiController]
[Route("api/[controller]")]
public class BranchAdminController : ControllerBase
{
    private readonly ISonarService _sonar;
    private readonly IProjectRepository _projectRepo;
    private readonly IBranchRepository _branchRepo;
    private readonly ILogger<BranchAdminController> _logger;

    public BranchAdminController(ISonarService sonar, IProjectRepository projectRepo, IBranchRepository branchRepo, ILogger<BranchAdminController> logger)
    {
        _sonar = sonar;
        _projectRepo = projectRepo;
        _branchRepo = branchRepo;
        _logger = logger;
    }

    [HttpPost("refresh/project/{projectKey}")]
    public async Task<IActionResult> RefreshProjectBranches(string projectKey)
    {
        if (string.IsNullOrEmpty(projectKey)) return BadRequest("projectKey is required");

        var project = await _projectRepo.GetProjectByKeyAsync(projectKey);
        if (project == null) return NotFound("Project not found");

        try
        {
            var (count, sample) = await FetchAndStoreBranches(project.ProjectId, projectKey);
            return Ok(new { projectKey, projectId = project.ProjectId, branchesStored = count, samples = sample });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to refresh branches for project {ProjectKey}", projectKey);
            return StatusCode(500, "Refresh failed");
        }
    }

    [HttpPost("refresh/all")]
    public async Task<IActionResult> RefreshAllBranches()
    {
        var projects = await _projectRepo.GetProjectsAsync();
        var results = new List<object>();

        foreach (var p in projects)
        {
            try
            {
                var (count, sample) = await FetchAndStoreBranches(p.ProjectId, p.ProjectKey);
                results.Add(new { projectKey = p.ProjectKey, projectId = p.ProjectId, branchesStored = count });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to refresh branches for project {ProjectKey}", p.ProjectKey);
                results.Add(new { projectKey = p.ProjectKey, projectId = p.ProjectId, error = ex.Message });
            }
        }

        return Ok(results);
    }

    private async Task<(int count, List<object> samples)> FetchAndStoreBranches(int projectId, string projectKey)
    {
        var raw = await _sonar.GetProjectBranchesRawAsync(projectKey);
        var json = JsonDocument.Parse(raw);
        var blist = new List<Branch>();
        var samples = new List<object>();

        if (!json.RootElement.TryGetProperty("branches", out var branches))
            return (0, samples);

        foreach (var be in branches.EnumerateArray())
        {
            var name = be.TryGetProperty("name", out var ne) && ne.ValueKind == JsonValueKind.String ? ne.GetString() ?? string.Empty : string.Empty;
            var isMain = be.TryGetProperty("isMain", out var im) && im.ValueKind == JsonValueKind.True;
            var type = be.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            DateTime? analysisDate = null;
            if (be.TryGetProperty("analysisDate", out var ad) && ad.ValueKind == JsonValueKind.String)
            {
                var adraw = ad.GetString();
                if (!string.IsNullOrEmpty(adraw))
                {
                    string toParse = adraw;
                    if (toParse.Length >= 5 && (toParse.EndsWith("+0000") || toParse.EndsWith("-0000")))
                    {
                        toParse = toParse.Substring(0, toParse.Length - 5) + toParse.Substring(toParse.Length - 5, 3) + ":" + toParse.Substring(toParse.Length - 2);
                    }
                    if (DateTimeOffset.TryParse(toParse, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dto))
                    {
                        analysisDate = dto.UtcDateTime;
                    }
                }
            }

            var branchUuid = be.TryGetProperty("branchId", out var bid) && bid.ValueKind == JsonValueKind.String ? bid.GetString() : null;

            blist.Add(new Branch
            {
                ProjectId = projectId,
                Name = name,
                IsMain = isMain,
                Type = type,
                AnalysisDate = analysisDate,
                BranchUuid = branchUuid
            });

            if (samples.Count < 5)
                samples.Add(new { name, isMain, type, analysisDate, branchUuid });
        }

        if (blist.Count > 0)
            await _branchRepo.InsertBranchesAsync(projectId, blist);

        return (blist.Count, samples);
    }
}
