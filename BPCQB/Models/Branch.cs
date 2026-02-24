public class Branch
{
    public int BranchId { get; set; }
    public int ProjectId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsMain { get; set; }
    public string? Type { get; set; }
    public DateTime? AnalysisDate { get; set; }
    public string? BranchUuid { get; set; }
}
