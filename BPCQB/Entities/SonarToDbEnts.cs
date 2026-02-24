namespace Entities
{
    // Marker attribute classes live in EntityTags.cs in the same namespace.

    /// <summary>
    /// Raw Sonar project/component as returned by SonarCloud `/api/components/search`.
    /// Fields kept minimal to what backend uses when importing projects.
    /// </summary>
    [SonarToDbEnt]
    public class SonarComponent
    {
        public string? Key { get; set; }
        public string? Name { get; set; }
        public string? Url { get; set; }
        public string? Organization { get; set; }
        public string? LastAnalysisDate { get; set; } // raw string from Sonar, parser lives in service
    }

    /// <summary>
    /// Raw Sonar branch element from `/api/project_branches/list`.
    /// </summary>
    [SonarToDbEnt]
    public class SonarBranch
    {
        public string? Name { get; set; }
        public bool IsMain { get; set; }
        public string? Type { get; set; }
        public string? AnalysisDate { get; set; } // raw string
        public string? BranchId { get; set; }
    }

    /// <summary>
    /// Minimal shape for measures component response `/api/measures/component`.
    /// Backend parses into metrics map; this type represents the JSON structure.
    /// </summary>
    [SonarToDbEnt]
    public class SonarMeasuresResponse
    {
        public SonarMeasuresComponent? Component { get; set; }
    }

    [SonarToDbEnt]
    public class SonarMeasuresComponent
    {
        public string? Key { get; set; }
        public SonarMeasure[]? Measures { get; set; }
    }

    [SonarToDbEnt]
    public class SonarMeasure
    {
        public string? Metric { get; set; }
        public string? Value { get; set; }
        public string? BestValue { get; set; }
    }

    /// <summary>
    /// Minimal issue representation from Sonar `/api/issues/search`.
    /// </summary>
    [SonarToDbEnt]
    public class SonarIssue
    {
        public string? Key { get; set; }
        public string? Severity { get; set; }
        public string? Message { get; set; }
        public string? Component { get; set; }
        public string? CreationDate { get; set; }
        public string? Status { get; set; }
        public string? Type { get; set; }
    }

    /// <summary>
    /// Quality gate raw response (/api/qualitygates/project_status) minimal shape.
    /// Backend stores raw JSON as well, but this class captures common fields.
    /// </summary>
    [SonarToDbEnt]
    public class SonarQualityGate
    {
        public string? ProjectKey { get; set; }
        public string? Status { get; set; }
        public object? Raw { get; set; }
    }
}
