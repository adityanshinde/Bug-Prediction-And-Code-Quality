using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using System.Globalization;

[ApiController]
[Route("api/[controller]")]
public class ProjectsImportController : ControllerBase
{
    private readonly ISonarService _sonar;
    private readonly IProjectRepository _repo;
    private readonly IBranchRepository _branchRepo;
    private readonly ILogger<ProjectsImportController> _logger;

    public ProjectsImportController(ISonarService sonar, IProjectRepository repo, IBranchRepository branchRepo, ILogger<ProjectsImportController> logger)
    {
        _sonar = sonar;
        _repo = repo;
        _branchRepo = branchRepo;
        _logger = logger;
    }

    [HttpPost("from-org")]
    public async Task<IActionResult> ImportFromOrg([FromBody] ImportRequest req)
    {
        if (req == null || string.IsNullOrEmpty(req.Organization))
            return BadRequest("organization is required");

        int inserted = 0;
        int skipped = 0;
        int updated = 0;
        int page = 1;
        var parsedSamples = new List<object>();

        while (true)
        {
            var raw = await _sonar.GetProjectsByOrganizationRawAsync(req.Organization, ps: 500, p: page);
            var json = JsonDocument.Parse(raw);
            if (!json.RootElement.TryGetProperty("components", out var components)) break;

            int count = 0;
            foreach (var comp in components.EnumerateArray())
            {
                var key = comp.GetProperty("key").GetString();
                var name = comp.GetProperty("name").GetString();

                string? repo = null;
                if (comp.TryGetProperty("url", out var urlElem) && urlElem.ValueKind == JsonValueKind.String)
                {
                    repo = urlElem.GetString();
                }

                string org = comp.TryGetProperty("organization", out var orgElem) && orgElem.ValueKind == JsonValueKind.String
                    ? orgElem.GetString() ?? req.Organization
                    : req.Organization;

                DateTime? lastAnalysis = null;
                if (comp.TryGetProperty("lastAnalysisDate", out var lad) && lad.ValueKind == JsonValueKind.String)
                {
                    var rawDate = lad.GetString();
                    if (!string.IsNullOrEmpty(rawDate))
                    {
                        string toParse = rawDate;
                        if (toParse.Length >= 5 && (toParse.EndsWith("+0000") || toParse.EndsWith("-0000")))
                        {
                            toParse = toParse.Substring(0, toParse.Length - 5) + toParse.Substring(toParse.Length - 5, 3) + ":" + toParse.Substring(toParse.Length - 2);
                        }

                        if (DateTimeOffset.TryParse(toParse, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dto))
                        {
                            lastAnalysis = dto.UtcDateTime;
                        }
                        else if (DateTime.TryParse(rawDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dt))
                        {
                            lastAnalysis = dt;
                        }
                    }
                }

                if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(name))
                    continue;

                var existing = await _repo.GetProjectByKeyAsync(key);
                if (existing != null)
                {
                    skipped++;
                    // update organization, repo or lastAnalysis if not set or older
                    var toUpdateOrg = string.IsNullOrEmpty(existing.Organization) && !string.IsNullOrEmpty(org);
                    var toUpdateRepo = string.IsNullOrEmpty(existing.RepoUrl) && !string.IsNullOrEmpty(repo);
                    var toUpdateLastAnalysis = lastAnalysis.HasValue && (!existing.LastAnalysisDate.HasValue || existing.LastAnalysisDate.Value < lastAnalysis.Value);

                    if (toUpdateOrg)
                    {
                        await _repo.UpdateProjectOrganizationAsync(existing.ProjectId, org);
                        updated++;
                    }
                    if (toUpdateRepo)
                    {
                        await _repo.UpdateProjectRepoUrlAsync(existing.ProjectId, repo);
                        updated++;
                    }
                    if (toUpdateLastAnalysis)
                    {
                        await _repo.UpdateProjectLastAnalysisDateAsync(existing.ProjectId, lastAnalysis.Value);
                        updated++;
                    }

                    // fetch and store branches for this project
                    try
                    {
                        var rawBranches = await _sonar.GetProjectBranchesRawAsync(key);
                        var bj = JsonDocument.Parse(rawBranches);
                        if (bj.RootElement.TryGetProperty("branches", out var branchArr))
                        {
                            var blist = new List<Branch>();
                            foreach (var be in branchArr.EnumerateArray())
                            {
                                var bname = be.GetProperty("name").GetString();
                                var isMain = be.GetProperty("isMain").GetBoolean();
                                var type = be.TryGetProperty("type", out var t) ? t.GetString() : null;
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
                                var branch = new Branch
                                {
                                    ProjectId = existing.ProjectId,
                                    Name = bname ?? string.Empty,
                                    IsMain = isMain,
                                    Type = type,
                                    AnalysisDate = analysisDate,
                                    BranchUuid = be.TryGetProperty("branchId", out var bid) && bid.ValueKind == JsonValueKind.String ? bid.GetString() : null
                                };
                                blist.Add(branch);
                            }

                            if (blist.Count > 0)
                                await _branchRepo.InsertBranchesAsync(existing.ProjectId, blist);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to fetch branches for project {Key}", key);
                    }

                    continue;
                }

                var project = new Project { ProjectKey = key, Name = name, RepoUrl = repo, Organization = org, LastAnalysisDate = lastAnalysis };
                var newId = await _repo.InsertProjectAsync(project);
                inserted++;
                count++;

                // fetch and store branches for new project
                try
                {
                    var rawBranches = await _sonar.GetProjectBranchesRawAsync(key);
                    var bj = JsonDocument.Parse(rawBranches);
                    if (bj.RootElement.TryGetProperty("branches", out var branchArr))
                    {
                        var blist = new List<Branch>();
                        foreach (var be in branchArr.EnumerateArray())
                        {
                            var bname = be.GetProperty("name").GetString();
                            var isMain = be.GetProperty("isMain").GetBoolean();
                            var type = be.TryGetProperty("type", out var t) ? t.GetString() : null;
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
                            var branch = new Branch
                            {
                                ProjectId = newId,
                                Name = bname ?? string.Empty,
                                IsMain = isMain,
                                Type = type,
                                AnalysisDate = analysisDate,
                                BranchUuid = be.TryGetProperty("branchId", out var bid) && bid.ValueKind == JsonValueKind.String ? bid.GetString() : null
                            };
                            blist.Add(branch);
                        }

                        if (blist.Count > 0)
                            await _branchRepo.InsertBranchesAsync(newId, blist);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to fetch branches for new project {Key}", key);
                }

                if (parsedSamples.Count < 5)
                {
                    parsedSamples.Add(new { key, org, repo, lastAnalysis });
                }
            }

            if (count == 0 || components.GetArrayLength() < 500) break;
            page++;
        }

        return Ok(new { inserted, skipped, updated, samples = parsedSamples });
    }
}

public class ImportRequest
{
    public string Organization { get; set; } = string.Empty;
}
