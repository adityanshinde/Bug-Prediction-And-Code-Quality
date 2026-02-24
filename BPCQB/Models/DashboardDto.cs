public class DashboardDto
{
    public int ScanId { get; set; }
    public Dictionary<string, double?> Metrics { get; set; } = new();
    public RiskResult? Risk { get; set; }
    public QualityGateResult? QualityGate { get; set; }
}
