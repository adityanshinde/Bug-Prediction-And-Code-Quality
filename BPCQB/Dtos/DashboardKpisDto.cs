public class DashboardKpisDto
{
    public int ScanId { get; set; }
    public Dictionary<string, double?> Kpis { get; set; } = new();
    public string? QualityGate { get; set; }
    public RiskResult? Risk { get; set; }
}

public class IssueDistributionDto
{
    public int ScanId { get; set; }
    public int Total { get; set; }
    public Dictionary<string, int> BySeverity { get; set; } = new();
}

public class ScanDto
{
    public int ScanId { get; set; }
    public int ProjectId { get; set; }
    public string Branch { get; set; } = string.Empty;
    public string? SonarAnalysisId { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? Date { get; set; }
    public string? Commit { get; set; }
    public string? ReportUrl { get; set; }
}

public class RecentScansResponse
{
    public IEnumerable<ScanDto> Scans { get; set; } = new List<ScanDto>();
    public PaginationDto Pagination { get; set; } = new PaginationDto();
}

public class PaginationDto
{
    public int Total { get; set; }
    public int Page { get; set; }
    public int Limit { get; set; }
}
