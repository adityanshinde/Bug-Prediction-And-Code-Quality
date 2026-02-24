using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

public class BranchRepository : IBranchRepository
{
    private readonly AdoHelper _ado;
    private readonly ILogger<BranchRepository> _logger;

    public BranchRepository(AdoHelper ado, ILogger<BranchRepository> logger)
    {
        _ado = ado;
        _logger = logger;
    }

    public async Task InsertBranchesAsync(int projectId, IEnumerable<Branch> branches)
    {
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var tx = conn.BeginTransaction();
        try
        {
            using var del = conn.CreateCommand();
            del.CommandType = CommandType.StoredProcedure;
            del.CommandText = "sp_DeleteBranchesByProject";
            del.Transaction = tx;
            del.Parameters.Add(new SqlParameter("@ProjectId", SqlDbType.Int) { Value = projectId });
            await del.ExecuteNonQueryAsync();

            foreach (var b in branches)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandText = "sp_InsertBranch";
                cmd.Transaction = tx;
                cmd.Parameters.Add(new SqlParameter("@ProjectId", SqlDbType.Int) { Value = projectId });
                cmd.Parameters.Add(new SqlParameter("@Name", SqlDbType.NVarChar, 200) { Value = b.Name });
                cmd.Parameters.Add(new SqlParameter("@IsMain", SqlDbType.Bit) { Value = b.IsMain });
                cmd.Parameters.Add(new SqlParameter("@Type", SqlDbType.NVarChar, 50) { Value = (object?)b.Type ?? DBNull.Value });
                cmd.Parameters.Add(new SqlParameter("@AnalysisDate", SqlDbType.DateTime2) { Value = (object?)b.AnalysisDate ?? DBNull.Value });
                cmd.Parameters.Add(new SqlParameter("@BranchUuid", SqlDbType.NVarChar, 200) { Value = (object?)b.BranchUuid ?? DBNull.Value });
                await cmd.ExecuteNonQueryAsync();
            }

            tx.Commit();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to insert branches for project {ProjectId}", projectId);
            try { tx.Rollback(); } catch { }
            throw;
        }
    }

    public async Task<IEnumerable<Branch>> GetBranchesByProjectAsync(int projectId)
    {
        var list = new List<Branch>();
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandType = CommandType.StoredProcedure;
        cmd.CommandText = "sp_GetBranchesByProject";
        cmd.Parameters.AddWithValue("@ProjectId", projectId);

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Branch
            {
                BranchId = reader.GetInt32(reader.GetOrdinal("BranchId")),
                ProjectId = reader.GetInt32(reader.GetOrdinal("ProjectId")),
                Name = reader.GetString(reader.GetOrdinal("Name")),
                IsMain = reader.GetBoolean(reader.GetOrdinal("IsMain")),
                Type = reader.IsDBNull(reader.GetOrdinal("Type")) ? null : reader.GetString(reader.GetOrdinal("Type")),
                AnalysisDate = reader.IsDBNull(reader.GetOrdinal("AnalysisDate")) ? null : reader.GetDateTime(reader.GetOrdinal("AnalysisDate")),
                BranchUuid = reader.IsDBNull(reader.GetOrdinal("BranchUuid")) ? null : reader.GetString(reader.GetOrdinal("BranchUuid"))
            });
        }

        return list;
    }
}
