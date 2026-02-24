using Microsoft.Extensions.Hosting;

public class StartupRequeueService : IHostedService
{
    private readonly ILogger<StartupRequeueService> _logger;
    private readonly IBackgroundTaskQueue _queue;
    private readonly AdoHelper _ado;

    public StartupRequeueService(ILogger<StartupRequeueService> logger, IBackgroundTaskQueue queue, AdoHelper ado)
    {
        _logger = logger;
        _queue = queue;
        _ado = ado;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("StartupRequeueService: scanning for PENDING sync jobs to re-enqueue");
            using var conn = _ado.GetConnection();
            await conn.OpenAsync(cancellationToken);
            using var cmd = conn.CreateCommand();
            cmd.CommandType = System.Data.CommandType.Text;
            cmd.CommandText = "SELECT JobId, ProjectKey, Branch FROM SyncJobs WHERE Status = 'PENDING' ORDER BY EnqueuedAt";

            using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            var count = 0;
            while (await reader.ReadAsync(cancellationToken))
            {
                var jobId = reader.GetInt32(reader.GetOrdinal("JobId"));
                var projectKey = reader.IsDBNull(reader.GetOrdinal("ProjectKey")) ? null : reader.GetString(reader.GetOrdinal("ProjectKey"));
                var branch = reader.IsDBNull(reader.GetOrdinal("Branch")) ? null : reader.GetString(reader.GetOrdinal("Branch"));

                var job = new SyncJob(projectKey ?? string.Empty, branch ?? string.Empty, jobId);
                await _queue.EnqueueAsync(job);
                count++;
            }

            _logger.LogInformation("StartupRequeueService: enqueued {Count} pending jobs", count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "StartupRequeueService failed to re-enqueue pending jobs");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        // nothing to do
        return Task.CompletedTask;
    }
}
