using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

public interface IBackgroundTaskQueue
{
    ValueTask EnqueueAsync(SyncJob job);
    ValueTask<SyncJob> DequeueAsync(CancellationToken cancellationToken);
    Task<int> InsertJobRecordAsync(string? projectKey, string? branch);
    Task MarkJobStartedAsync(int jobId);
    Task MarkJobCompletedAsync(int jobId, string status, string? message = null);
}

public record SyncJob(string ProjectKey, string Branch, int? JobId = null);
