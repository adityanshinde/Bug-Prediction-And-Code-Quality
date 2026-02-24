public class QualityGateResult
{
    public int QualityGateId { get; set; }
    public int ScanId { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool IgnoredConditions { get; set; }
    public string? RawJson { get; set; }
    public DateTime CreatedAt { get; set; }
}
