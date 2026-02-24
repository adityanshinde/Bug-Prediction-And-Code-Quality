using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class SyncJobsController : ControllerBase
{
    private readonly AdoHelper _ado;
    private readonly IBackgroundTaskQueue _queue;

    public SyncJobsController(AdoHelper ado, IBackgroundTaskQueue queue)
    {
        _ado = ado;
        _queue = queue;
    }

    [HttpGet("recent")]
    public async Task<IActionResult> GetRecent([FromQuery] int top = 50)
    {
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandType = System.Data.CommandType.Text;
        cmd.CommandText = "SELECT TOP(@Top) JobId, ProjectKey, Branch, Status, EnqueuedAt, StartedAt, CompletedAt, Message FROM SyncJobs ORDER BY EnqueuedAt DESC";
        cmd.Parameters.AddWithValue("@Top", top);

        using var reader = await cmd.ExecuteReaderAsync();
        var list = new List<object>();
        while (await reader.ReadAsync())
        {
            list.Add(new
            {
                JobId = reader.GetInt32(reader.GetOrdinal("JobId")),
                ProjectKey = reader.IsDBNull(reader.GetOrdinal("ProjectKey")) ? null : reader.GetString(reader.GetOrdinal("ProjectKey")),
                Branch = reader.IsDBNull(reader.GetOrdinal("Branch")) ? null : reader.GetString(reader.GetOrdinal("Branch")),
                Status = reader.GetString(reader.GetOrdinal("Status")),
                EnqueuedAt = reader.GetDateTime(reader.GetOrdinal("EnqueuedAt")),
                StartedAt = reader.IsDBNull(reader.GetOrdinal("StartedAt")) ? (DateTime?)null : reader.GetDateTime(reader.GetOrdinal("StartedAt")),
                CompletedAt = reader.IsDBNull(reader.GetOrdinal("CompletedAt")) ? (DateTime?)null : reader.GetDateTime(reader.GetOrdinal("CompletedAt")),
                Message = reader.IsDBNull(reader.GetOrdinal("Message")) ? null : reader.GetString(reader.GetOrdinal("Message"))
            });
        }

        return Ok(list);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandType = System.Data.CommandType.Text;
        cmd.CommandText = "SELECT JobId, ProjectKey, Branch, Status, EnqueuedAt, StartedAt, CompletedAt, Message FROM SyncJobs WHERE JobId = @JobId";
        cmd.Parameters.AddWithValue("@JobId", id);

        using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            var obj = new
            {
                JobId = reader.GetInt32(reader.GetOrdinal("JobId")),
                ProjectKey = reader.IsDBNull(reader.GetOrdinal("ProjectKey")) ? null : reader.GetString(reader.GetOrdinal("ProjectKey")),
                Branch = reader.IsDBNull(reader.GetOrdinal("Branch")) ? null : reader.GetString(reader.GetOrdinal("Branch")),
                Status = reader.GetString(reader.GetOrdinal("Status")),
                EnqueuedAt = reader.GetDateTime(reader.GetOrdinal("EnqueuedAt")),
                StartedAt = reader.IsDBNull(reader.GetOrdinal("StartedAt")) ? (DateTime?)null : reader.GetDateTime(reader.GetOrdinal("StartedAt")),
                CompletedAt = reader.IsDBNull(reader.GetOrdinal("CompletedAt")) ? (DateTime?)null : reader.GetDateTime(reader.GetOrdinal("CompletedAt")),
                Message = reader.IsDBNull(reader.GetOrdinal("Message")) ? null : reader.GetString(reader.GetOrdinal("Message"))
            };

            return Ok(obj);
        }

        return NotFound();
    }

    [HttpPost("{id:int}/retry")]
    public async Task<IActionResult> Retry(int id)
    {
        // read job row
        using var conn = _ado.GetConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandType = System.Data.CommandType.Text;
        cmd.CommandText = "SELECT JobId, ProjectKey, Branch, Status FROM SyncJobs WHERE JobId = @JobId";
        cmd.Parameters.AddWithValue("@JobId", id);

        using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return NotFound();

        var status = reader.GetString(reader.GetOrdinal("Status"));
        var projectKey = reader.IsDBNull(reader.GetOrdinal("ProjectKey")) ? null : reader.GetString(reader.GetOrdinal("ProjectKey"));
        var branch = reader.IsDBNull(reader.GetOrdinal("Branch")) ? null : reader.GetString(reader.GetOrdinal("Branch"));

        await reader.CloseAsync();

        if (status == "IN_PROGRESS") return BadRequest("Job is in progress");

        // Insert a new job record and enqueue
        var newJobId = await _queue.InsertJobRecordAsync(projectKey, branch);
        await _queue.EnqueueAsync(new SyncJob(projectKey ?? string.Empty, branch ?? string.Empty, newJobId));

        return Accepted(new { enqueued = 1, newJobId });
    }
}
