using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

public interface IScanRepository
{
    Task<int> InsertScanAsync(int projectId, string branch, SqlTransaction? tx = null);
    Task UpdateScanStatusAsync(int scanId, string status, SqlTransaction? tx = null);
    Task InsertScanMetricAsync(int scanId, string metricKey, double? metricValue, SqlTransaction? tx = null);
    Task InsertQualityGateAsync(int scanId, string status, bool ignoredConditions, string? rawJson, SqlTransaction? tx = null);
    Task InsertRiskScoreAsync(int scanId, int riskScore, string riskLevel, SqlTransaction? tx = null);
    Task InsertIssueSnapshotAsync(int scanId, string issueKey, string severity, string issueType, string? component, string? message, SqlTransaction? tx = null);
    Task<IEnumerable<Scan>> GetScansByProjectAsync(int projectId);
    Task<Dictionary<string, double?>> GetMetricsByScanAsync(int scanId);
    Task<RiskResult?> GetRiskByScanAsync(int scanId);
    Task<QualityGateResult?> GetQualityGateByScanAsync(int scanId);
    Task<IEnumerable<IssueSnapshot>> GetIssuesByScanAsync(int scanId);
    Task<DashboardDto> GetDashboardDataAsync(int scanId);
}
