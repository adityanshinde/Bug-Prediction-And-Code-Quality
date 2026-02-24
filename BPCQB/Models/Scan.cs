using Entities;

[DbToFrontendEnt]
public class Scan
{
    public int ScanId { get; set; }
    public int ProjectId { get; set; }
    public string Branch { get; set; } = "main";
    public string? SonarAnalysisId { get; set; }
    public string Status { get; set; } = "IN_PROGRESS";

    // Optional artifact fields populated when available from DB / Sonar
    public DateTime? ScanDate { get; set; }
    public string? Commit { get; set; }
    public string? ReportUrl { get; set; }
}
