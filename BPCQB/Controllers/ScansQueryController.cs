using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class ScansQueryController : ControllerBase
{
    private readonly IScanRepository _scanRepo;

    public ScansQueryController(IScanRepository scanRepo)
    {
        _scanRepo = scanRepo;
    }

    [HttpGet("{projectId:int}")]
    public async Task<IActionResult> GetScansByProject(int projectId)
    {
        var scans = await _scanRepo.GetScansByProjectAsync(projectId);
        return Ok(scans);
    }

    [HttpGet("dashboard/{scanId:int}")]
    public async Task<IActionResult> GetDashboard(int scanId)
    {
        var dto = await _scanRepo.GetDashboardDataAsync(scanId);
        if (dto == null) return NotFound();
        return Ok(dto);
    }

    [HttpGet("risk/project/{scanId:int}")]
    public async Task<IActionResult> GetRiskByScan(int scanId)
    {
        var risk = await _scanRepo.GetRiskByScanAsync(scanId);
        if (risk == null) return NotFound();
        return Ok(risk);
    }

    [HttpGet("risk/modules/{scanId:int}")]
    public async Task<IActionResult> GetRiskModules(int scanId)
    {
        // Placeholder: modules-level risk not yet implemented, return metrics as module proxies
        var metrics = await _scanRepo.GetMetricsByScanAsync(scanId);
        return Ok(metrics);
    }

    [HttpGet("quality-gate/{scanId:int}")]
    public async Task<IActionResult> GetQualityGate(int scanId)
    {
        var qg = await _scanRepo.GetQualityGateByScanAsync(scanId);
        if (qg == null) return NotFound();
        return Ok(qg);
    }
}
