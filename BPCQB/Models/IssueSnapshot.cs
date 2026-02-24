public class IssueSnapshot
{
    public int IssueSnapshotId { get; set; }
    public int ScanId { get; set; }
    public string IssueKey { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string IssueType { get; set; } = string.Empty;
    public string? Component { get; set; }
    public string? Message { get; set; }
    public DateTime CreatedAt { get; set; }
}
