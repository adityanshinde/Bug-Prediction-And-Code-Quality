using Microsoft.AspNetCore.Mvc;
using System.Linq;

[ApiController]
[Route("api/[controller]")]
public class DashboardController : ControllerBase
{
    private readonly IScanRepository _scanRepo;
    private readonly IProjectRepository _projectRepo;

    public DashboardController(IScanRepository scanRepo, IProjectRepository projectRepo)
    {
        _scanRepo = scanRepo;
        _projectRepo = projectRepo;
    }

    // GET /api/dashboard/kpis?projectId={id}&scanId={id}
    [HttpGet("kpis")]
    public async Task<IActionResult> GetKpis(int? projectId = null, int? scanId = null)
    {
        var resolvedScanId = await ResolveScanIdAsync(projectId, scanId);
        if (resolvedScanId == null) return NotFound("No scan found for requested project/scan.");

        var dto = await _scanRepo.GetDashboardDataAsync(resolvedScanId.Value);
        if (dto == null) return NotFound();

        // Select common KPI metrics (safe lookup)
        var metrics = new Dictionary<string, double?>();
        string[] kpiKeys = { "bugs", "vulnerabilities", "code_smells", "coverage", "duplicated_lines_density", "ncloc" };
        foreach (var k in kpiKeys)
        {
            dto.Metrics.TryGetValue(k, out var v);
            metrics[k] = v;
        }

        return Ok(new
        {
            scanId = dto.ScanId,
            kpis = metrics,
            qualityGate = dto.QualityGate?.Status,
            risk = dto.Risk
        });
    }

    // GET /api/dashboard/issue-distribution?projectId={id}&scanId={id}
    [HttpGet("issue-distribution")]
    public async Task<IActionResult> GetIssueDistribution(int? projectId = null, int? scanId = null)
    {
        var resolvedScanId = await ResolveScanIdAsync(projectId, scanId);
        if (resolvedScanId == null) return NotFound("No scan found for requested project/scan.");

        var issues = (await _scanRepo.GetIssuesByScanAsync(resolvedScanId.Value)).ToList();
        var total = issues.Count;
        var bySeverity = issues.GroupBy(i => i.Severity)
                               .ToDictionary(g => g.Key, g => g.Count());

        return Ok(new { scanId = resolvedScanId.Value, total, bySeverity });
    }

    // GET /api/dashboard/overall-risk?projectId={id}&scanId={id}
    [HttpGet("overall-risk")]
    public async Task<IActionResult> GetOverallRisk(int? projectId = null, int? scanId = null)
    {
        var resolvedScanId = await ResolveScanIdAsync(projectId, scanId);
        if (resolvedScanId == null) return NotFound("No scan found for requested project/scan.");

        var risk = await _scanRepo.GetRiskByScanAsync(resolvedScanId.Value);
        if (risk == null) return NotFound();

        return Ok(new { scanId = resolvedScanId.Value, risk });
    }

    // GET /api/dashboard/recent-scans?projectId={id}&count={n}
    [HttpGet("recent-scans")]
    public async Task<IActionResult> GetRecentScans(int projectId, int count = 10)
    {
        var scans = (await _scanRepo.GetScansByProjectAsync(projectId))
                    .OrderByDescending(s => s.ScanDate ?? DateTime.MinValue)
                    .Take(count)
                    .Select(s => new
                    {
                        s.ScanId,
                        s.ProjectId,
                        s.Branch,
                        s.SonarAnalysisId,
                        status = s.Status,
                        date = s.ScanDate,
                        commit = s.Commit,
                        reportUrl = s.ReportUrl
                    });

        return Ok(new { scans = scans, pagination = new { total = scans.Count(), page = 1, limit = count } });
    }

    // Helper: resolve scanId from either provided scanId, or latest scan for projectId
    private async Task<int?> ResolveScanIdAsync(int? projectId, int? scanId)
    {
        if (scanId.HasValue)
        {
            if (!projectId.HasValue)
                return scanId.Value;

            // If both projectId and scanId provided, verify that the scan belongs to the project
            var scansForProject = await _scanRepo.GetScansByProjectAsync(projectId.Value);
            var match = scansForProject.FirstOrDefault(s => s.ScanId == scanId.Value);
            if (match != null) return scanId.Value;
            return null; // mismatch -> caller will return NotFound
        }

        if (!projectId.HasValue) return null;

        var scans = await _scanRepo.GetScansByProjectAsync(projectId.Value);
        var latest = scans.OrderByDescending(s => s.ScanDate ?? DateTime.MinValue).FirstOrDefault();
        return latest?.ScanId;
    }
}