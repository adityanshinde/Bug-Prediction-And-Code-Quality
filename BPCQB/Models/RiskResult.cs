public class RiskResult
{
    public int RiskScoreId { get; set; }
    public int ScanId { get; set; }
    public int RiskScore { get; set; }
    public string RiskLevel { get; set; } = string.Empty;
    public DateTime CalculatedAt { get; set; }
}
