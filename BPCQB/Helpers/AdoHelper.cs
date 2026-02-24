using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

public class AdoHelper
{
    private readonly string _connectionString;

    public AdoHelper(IConfiguration config)
    {
        _connectionString = config.GetConnectionString("DefaultConnection") ?? config["ConnectionStrings:DefaultConnection"];
        if (string.IsNullOrEmpty(_connectionString))
            throw new InvalidOperationException("Database connection string 'DefaultConnection' is not configured.");
    }

    public SqlConnection GetConnection()
    {
        var conn = new SqlConnection(_connectionString);
        return conn;
    }

    public SqlCommand CreateStoredProcedureCommand(SqlConnection conn, string procName, SqlTransaction? tx = null)
    {
        var cmd = conn.CreateCommand();
        cmd.CommandType = CommandType.StoredProcedure;
        cmd.CommandText = procName;
        if (tx != null)
            cmd.Transaction = tx;
        return cmd;
    }
}
