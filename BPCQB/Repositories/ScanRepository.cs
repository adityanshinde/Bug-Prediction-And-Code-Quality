using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;

public class ScanRepository : IScanRepository
{
    private readonly AdoHelper _ado;
    private readonly ILogger<ScanRepository> _logger;

    public ScanRepository(AdoHelper ado, ILogger<ScanRepository> logger)
    {
        _ado = ado;
        _logger = logger;
    }

    public async Task<int> InsertScanAsync(int projectId, string branch, SqlTransaction? tx = null)
    {
        if (tx != null)
        {
            using var cmdTx = tx.Connection!.CreateCommand();
            cmdTx.CommandType = CommandType.StoredProcedure;
            cmdTx.CommandText = "sp_InsertScan";
            cmdTx.Transaction = tx;

            cmdTx.Parameters.Add(new SqlParameter("@ProjectId", SqlDbType.Int) { Value = projectId });
            cmdTx.Parameters.Add(new SqlParameter("@Branch", SqlDbType.NVarChar, 100) { Value = branch });
            cmdTx.Parameters.Add(new SqlParameter("@Status", SqlDbType.NVarChar, 50) { Value = "IN_PROGRESS" });

            var result = await cmdTx.ExecuteScalarAsync();
            return Convert.ToInt32(result);
        }

        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_InsertScan");
        cmd.Parameters.AddWithValue("@ProjectId", projectId);
        cmd.Parameters.AddWithValue("@Branch", branch);
        cmd.Parameters.AddWithValue("@Status", "IN_PROGRESS");

        var res = await cmd.ExecuteScalarAsync();
        return Convert.ToInt32(res);
    }

    public async Task UpdateScanStatusAsync(int scanId, string status, SqlTransaction? tx = null)
    {
        if (tx != null)
        {
            using var cmdTx = tx.Connection!.CreateCommand();
            cmdTx.CommandType = CommandType.StoredProcedure;
            cmdTx.CommandText = "sp_UpdateScanStatus";
            cmdTx.Transaction = tx;
            cmdTx.Parameters.Add(new SqlParameter("@ScanId", SqlDbType.Int) { Value = scanId });
            cmdTx.Parameters.Add(new SqlParameter("@Status", SqlDbType.NVarChar, 50) { Value = status });
            await cmdTx.ExecuteNonQueryAsync();
            return;
        }

        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_UpdateScanStatus");
        cmd.Parameters.AddWithValue("@ScanId", scanId);
        cmd.Parameters.AddWithValue("@Status", status);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task InsertScanMetricAsync(int scanId, string metricKey, double? metricValue, SqlTransaction? tx = null)
    {
        if (tx != null)
        {
            using var cmdTx = tx.Connection!.CreateCommand();
            cmdTx.CommandType = CommandType.StoredProcedure;
            cmdTx.CommandText = "sp_InsertScanMetric";
            cmdTx.Transaction = tx;

            cmdTx.Parameters.Add(new SqlParameter("@ScanId", SqlDbType.Int) { Value = scanId });
            cmdTx.Parameters.Add(new SqlParameter("@MetricKey", SqlDbType.NVarChar, 100) { Value = metricKey });
            cmdTx.Parameters.Add(new SqlParameter("@MetricValue", SqlDbType.Float) { Value = (object?)metricValue ?? DBNull.Value });

            await cmdTx.ExecuteNonQueryAsync();
            return;
        }

        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_InsertScanMetric");
        cmd.Parameters.AddWithValue("@ScanId", scanId);
        cmd.Parameters.AddWithValue("@MetricKey", metricKey);
        cmd.Parameters.AddWithValue("@MetricValue", metricValue ?? (object)DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task InsertQualityGateAsync(int scanId, string status, bool ignoredConditions, string? rawJson, SqlTransaction? tx = null)
    {
        if (tx != null)
        {
            using var cmdTx = tx.Connection!.CreateCommand();
            cmdTx.CommandType = CommandType.StoredProcedure;
            cmdTx.CommandText = "sp_InsertQualityGate";
            cmdTx.Transaction = tx;

            cmdTx.Parameters.Add(new SqlParameter("@ScanId", SqlDbType.Int) { Value = scanId });
            cmdTx.Parameters.Add(new SqlParameter("@Status", SqlDbType.NVarChar, 50) { Value = status });
            cmdTx.Parameters.Add(new SqlParameter("@IgnoredConditions", SqlDbType.Bit) { Value = ignoredConditions });
            cmdTx.Parameters.Add(new SqlParameter("@RawJson", SqlDbType.NVarChar, -1) { Value = (object?)rawJson ?? DBNull.Value });

            await cmdTx.ExecuteNonQueryAsync();
            return;
        }

        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_InsertQualityGate");
        cmd.Parameters.AddWithValue("@ScanId", scanId);
        cmd.Parameters.AddWithValue("@Status", status);
        cmd.Parameters.AddWithValue("@IgnoredConditions", ignoredConditions);
        cmd.Parameters.AddWithValue("@RawJson", rawJson ?? (object)DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task InsertRiskScoreAsync(int scanId, int riskScore, string riskLevel, SqlTransaction? tx = null)
    {
        if (tx != null)
        {
            using var cmdTx = tx.Connection!.CreateCommand();
            cmdTx.CommandType = CommandType.StoredProcedure;
            cmdTx.CommandText = "sp_InsertRiskScore";
            cmdTx.Transaction = tx;

            cmdTx.Parameters.Add(new SqlParameter("@ScanId", SqlDbType.Int) { Value = scanId });
            cmdTx.Parameters.Add(new SqlParameter("@RiskScore", SqlDbType.Int) { Value = riskScore });
            cmdTx.Parameters.Add(new SqlParameter("@RiskLevel", SqlDbType.NVarChar, 50) { Value = riskLevel });

            await cmdTx.ExecuteNonQueryAsync();
            return;
        }

        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_InsertRiskScore");
        cmd.Parameters.AddWithValue("@ScanId", scanId);
        cmd.Parameters.AddWithValue("@RiskScore", riskScore);
        cmd.Parameters.AddWithValue("@RiskLevel", riskLevel);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task InsertIssueSnapshotAsync(int scanId, string issueKey, string severity, string issueType, string? component, string? message, SqlTransaction? tx = null)
    {
        if (tx != null)
        {
            using var cmdTx = tx.Connection!.CreateCommand();
            cmdTx.CommandType = CommandType.StoredProcedure;
            cmdTx.CommandText = "sp_InsertIssueSnapshot";
            cmdTx.Transaction = tx;

            cmdTx.Parameters.Add(new SqlParameter("@ScanId", SqlDbType.Int) { Value = scanId });
            cmdTx.Parameters.Add(new SqlParameter("@IssueKey", SqlDbType.NVarChar, 200) { Value = issueKey });
            cmdTx.Parameters.Add(new SqlParameter("@Severity", SqlDbType.NVarChar, 50) { Value = severity });
            cmdTx.Parameters.Add(new SqlParameter("@IssueType", SqlDbType.NVarChar, 100) { Value = issueType });
            cmdTx.Parameters.Add(new SqlParameter("@Component", SqlDbType.NVarChar, 500) { Value = (object?)component ?? DBNull.Value });
            cmdTx.Parameters.Add(new SqlParameter("@Message", SqlDbType.NVarChar, -1) { Value = (object?)message ?? DBNull.Value });

            await cmdTx.ExecuteNonQueryAsync();
            return;
        }

        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_InsertIssueSnapshot");
        cmd.Parameters.AddWithValue("@ScanId", scanId);
        cmd.Parameters.AddWithValue("@IssueKey", issueKey);
        cmd.Parameters.AddWithValue("@Severity", severity);
        cmd.Parameters.AddWithValue("@IssueType", issueType);
        cmd.Parameters.AddWithValue("@Component", component ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@Message", message ?? (object)DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IEnumerable<Scan>> GetScansByProjectAsync(int projectId)
    {
        var list = new List<Scan>();
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_GetScansByProject");
        cmd.Parameters.AddWithValue("@ProjectId", projectId);

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var scan = new Scan
            {
                ScanId = reader.GetInt32(reader.GetOrdinal("ScanId")),
                ProjectId = reader.GetInt32(reader.GetOrdinal("ProjectId")),
                Branch = reader.GetString(reader.GetOrdinal("Branch")),
                SonarAnalysisId = reader.IsDBNull(reader.GetOrdinal("SonarAnalysisId")) ? null : reader.GetString(reader.GetOrdinal("SonarAnalysisId")),
                Status = reader.GetString(reader.GetOrdinal("Status")),
            };

            // optional fields
            if (ColumnExists(reader, "ScanDate") && !reader.IsDBNull(reader.GetOrdinal("ScanDate")))
            {
                scan.ScanDate = reader.GetDateTime(reader.GetOrdinal("ScanDate"));
            }
            if (ColumnExists(reader, "Commit") && !reader.IsDBNull(reader.GetOrdinal("Commit")))
            {
                scan.Commit = reader.GetString(reader.GetOrdinal("Commit"));
            }
            if (ColumnExists(reader, "ReportUrl") && !reader.IsDBNull(reader.GetOrdinal("ReportUrl")))
            {
                scan.ReportUrl = reader.GetString(reader.GetOrdinal("ReportUrl"));
            }

            list.Add(scan);
        }

        return list;
    }

    // helper to check if reader has column (avoids exceptions if SP doesn't return it)
    private static bool ColumnExists(SqlDataReader reader, string columnName)
    {
        try
        {
            return reader.GetOrdinal(columnName) >= 0;
        }
        catch (IndexOutOfRangeException)
        {
            return false;
        }
    }

    public async Task<Dictionary<string, double?>> GetMetricsByScanAsync(int scanId)
    {
        var dict = new Dictionary<string, double?>();
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_GetMetricsByScan");
        cmd.Parameters.AddWithValue("@ScanId", scanId);

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var key = reader.GetString(reader.GetOrdinal("MetricKey"));
            var val = reader.IsDBNull(reader.GetOrdinal("MetricValue")) ? (double?)null : reader.GetDouble(reader.GetOrdinal("MetricValue"));
            dict[key] = val;
        }

        return dict;
    }

    public async Task<RiskResult?> GetRiskByScanAsync(int scanId)
    {
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_GetRiskByScan");
        cmd.Parameters.AddWithValue("@ScanId", scanId);

        using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return new RiskResult
            {
                RiskScoreId = reader.GetInt32(reader.GetOrdinal("RiskScoreId")),
                ScanId = reader.GetInt32(reader.GetOrdinal("ScanId")),
                RiskScore = reader.GetInt32(reader.GetOrdinal("RiskScore")),
                RiskLevel = reader.GetString(reader.GetOrdinal("RiskLevel")),
                CalculatedAt = reader.GetDateTime(reader.GetOrdinal("CalculatedAt"))
            };
        }

        return null;
    }

    public async Task<QualityGateResult?> GetQualityGateByScanAsync(int scanId)
    {
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_GetQualityGateByScan");
        cmd.Parameters.AddWithValue("@ScanId", scanId);

        using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return new QualityGateResult
            {
                QualityGateId = reader.GetInt32(reader.GetOrdinal("QualityGateId")),
                ScanId = reader.GetInt32(reader.GetOrdinal("ScanId")),
                Status = reader.GetString(reader.GetOrdinal("Status")),
                IgnoredConditions = reader.GetBoolean(reader.GetOrdinal("IgnoredConditions")),
                RawJson = reader.IsDBNull(reader.GetOrdinal("RawJson")) ? null : reader.GetString(reader.GetOrdinal("RawJson")),
                CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
            };
        }

        return null;
    }

    public async Task<IEnumerable<IssueSnapshot>> GetIssuesByScanAsync(int scanId)
    {
        var list = new List<IssueSnapshot>();
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_GetIssuesByScan");
        cmd.Parameters.AddWithValue("@ScanId", scanId);

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new IssueSnapshot
            {
                IssueSnapshotId = reader.GetInt32(reader.GetOrdinal("IssueSnapshotId")),
                ScanId = reader.GetInt32(reader.GetOrdinal("ScanId")),
                IssueKey = reader.GetString(reader.GetOrdinal("IssueKey")),
                Severity = reader.GetString(reader.GetOrdinal("Severity")),
                IssueType = reader.GetString(reader.GetOrdinal("IssueType")),
                Component = reader.IsDBNull(reader.GetOrdinal("Component")) ? null : reader.GetString(reader.GetOrdinal("Component")),
                Message = reader.IsDBNull(reader.GetOrdinal("Message")) ? null : reader.GetString(reader.GetOrdinal("Message")),
                CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
            });
        }

        return list;
    }

    public async Task<DashboardDto> GetDashboardDataAsync(int scanId)
    {
        // Use sp_GetDashboardData which returns multiple result sets: metrics, risk, quality gate
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = _ado.CreateStoredProcedureCommand(conn, "sp_GetDashboardData");
        cmd.Parameters.AddWithValue("@ScanId", scanId);

        using var reader = await cmd.ExecuteReaderAsync();

        var metrics = new Dictionary<string, double?>();
        if (reader.HasRows)
        {
            while (await reader.ReadAsync())
            {
                var key = reader.GetString(reader.GetOrdinal("MetricKey"));
                var val = reader.IsDBNull(reader.GetOrdinal("MetricValue")) ? (double?)null : reader.GetDouble(reader.GetOrdinal("MetricValue"));
                metrics[key] = val;
            }
        }

        RiskResult? risk = null;
        if (await reader.NextResultAsync())
        {
            if (await reader.ReadAsync())
            {
                risk = new RiskResult
                {
                    RiskScoreId = reader.GetInt32(reader.GetOrdinal("RiskScoreId")),
                    ScanId = reader.GetInt32(reader.GetOrdinal("ScanId")),
                    RiskScore = reader.GetInt32(reader.GetOrdinal("RiskScore")),
                    RiskLevel = reader.GetString(reader.GetOrdinal("RiskLevel")),
                    CalculatedAt = reader.GetDateTime(reader.GetOrdinal("CalculatedAt"))
                };
            }
        }

        QualityGateResult? qg = null;
        if (await reader.NextResultAsync())
        {
            if (await reader.ReadAsync())
            {
                qg = new QualityGateResult
                {
                    QualityGateId = reader.GetInt32(reader.GetOrdinal("QualityGateId")),
                    ScanId = reader.GetInt32(reader.GetOrdinal("ScanId")),
                    Status = reader.GetString(reader.GetOrdinal("Status")),
                    IgnoredConditions = reader.GetBoolean(reader.GetOrdinal("IgnoredConditions")),
                    RawJson = reader.IsDBNull(reader.GetOrdinal("RawJson")) ? null : reader.GetString(reader.GetOrdinal("RawJson")),
                    CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
                };
            }
        }

        return new DashboardDto
        {
            ScanId = scanId,
            Metrics = metrics,
            Risk = risk,
            QualityGate = qg
        };
    }
}
