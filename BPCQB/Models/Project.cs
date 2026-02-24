using Entities;

[DbToFrontendEnt]
public class Project
{
    public int ProjectId { get; set; }
    public string ProjectKey { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? RepoUrl { get; set; }
    public string? Organization { get; set; }
    public DateTime? LastAnalysisDate { get; set; }
    public bool IsActive { get; set; }
}
