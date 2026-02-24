using System.Collections.Concurrent;
using System.Data;
using Microsoft.Data.SqlClient;

public class BackgroundTaskQueue : IBackgroundTaskQueue
{
    private readonly ConcurrentQueue<SyncJob> _jobs = new();
    private readonly SemaphoreSlim _signal = new(0);
    private readonly AdoHelper _ado;

    public BackgroundTaskQueue(AdoHelper ado)
    {
        _ado = ado;
    }

    public ValueTask EnqueueAsync(SyncJob job)
    {
        _jobs.Enqueue(job);
        _signal.Release();
        return ValueTask.CompletedTask;
    }

    public async ValueTask<SyncJob> DequeueAsync(CancellationToken cancellationToken)
    {
        await _signal.WaitAsync(cancellationToken);
        _jobs.TryDequeue(out var job);
        return job!;
    }

    public async Task<int> InsertJobRecordAsync(string? projectKey, string? branch)
    {
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandType = CommandType.Text;
        cmd.CommandText = "INSERT INTO SyncJobs (ProjectKey, Branch) VALUES (@ProjectKey, @Branch); SELECT SCOPE_IDENTITY();";
        cmd.Parameters.AddWithValue("@ProjectKey", projectKey ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@Branch", branch ?? (object)DBNull.Value);

        var res = await cmd.ExecuteScalarAsync();
        return Convert.ToInt32(res);
    }

    public async Task MarkJobStartedAsync(int jobId)
    {
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandType = CommandType.Text;
        cmd.CommandText = "UPDATE SyncJobs SET Status = 'IN_PROGRESS', StartedAt = SYSUTCDATETIME() WHERE JobId = @JobId";
        cmd.Parameters.AddWithValue("@JobId", jobId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task MarkJobCompletedAsync(int jobId, string status, string? message = null)
    {
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandType = CommandType.Text;
        cmd.CommandText = "UPDATE SyncJobs SET Status = @Status, CompletedAt = SYSUTCDATETIME(), Message = @Message WHERE JobId = @JobId";
        cmd.Parameters.AddWithValue("@Status", status);
        cmd.Parameters.AddWithValue("@Message", message ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@JobId", jobId);
        await cmd.ExecuteNonQueryAsync();
    }
}
