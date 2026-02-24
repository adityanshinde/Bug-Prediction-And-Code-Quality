using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Text.Json;

[ApiController]
[Route("api/[controller]")]
public class ScansController : ControllerBase
{
    private readonly IBackgroundTaskQueue _queue;
    private readonly IProjectRepository _projectRepo;
    private readonly IBranchRepository _branchRepo;

    public ScansController(IBackgroundTaskQueue queue, IProjectRepository projectRepo, IBranchRepository branchRepo)
    {
        _queue = queue;
        _projectRepo = projectRepo;
        _branchRepo = branchRepo;
    }

    [HttpPost("sync")]
    public async Task<IActionResult> Sync([FromBody] SyncRequest req)
    {
        // If request null, create default
        req ??= new SyncRequest();

        var jobs = new List<SyncJob>();
        if (!string.IsNullOrEmpty(req.ProjectKey))
        {
            var project = await _projectRepo.GetProjectByKeyAsync(req.ProjectKey);
            if (project == null) return NotFound("Project not found");

            // choose preferred branch: request branch -> stored IsMain -> most recent analysis -> fallback to 'main'
            string branchToUse = req.Branch ?? await GetPreferredBranchForProjectAsync(project.ProjectId) ?? "main";

            // Insert job record and get id
            var jobId = await _queue.InsertJobRecordAsync(req.ProjectKey, branchToUse);
            jobs.Add(new SyncJob(req.ProjectKey, branchToUse, jobId));
        }
        else
        {
            var projects = await _projectRepo.GetProjectsAsync();
            foreach (var p in projects)
            {
                // pick preferred branch for this project
                var preferred = await GetPreferredBranchForProjectAsync(p.ProjectId) ?? req.Branch ?? "main";
                var jobId = await _queue.InsertJobRecordAsync(p.ProjectKey, preferred);
                jobs.Add(new SyncJob(p.ProjectKey, preferred, jobId));
            }
        }

        foreach (var j in jobs)
        {
            await _queue.EnqueueAsync(j);
        }

        return Accepted(new { enqueued = jobs.Count });
    }

    private async Task<string?> GetPreferredBranchForProjectAsync(int projectId)
    {
        try
        {
            var branches = await _branchRepo.GetBranchesByProjectAsync(projectId);
            // prefer IsMain
            var main = branches.FirstOrDefault(b => b.IsMain);
            if (main != null) return main.Name;
            // else pick most recent AnalysisDate
            var recent = branches.Where(b => b.AnalysisDate.HasValue).OrderByDescending(b => b.AnalysisDate).FirstOrDefault();
            if (recent != null) return recent.Name;
            // else first branch if any
            var any = branches.FirstOrDefault();
            return any?.Name;
        }
        catch
        {
            return null;
        }
    }
}

public class SyncRequest
{
    public string? ProjectKey { get; set; }
    public string? Branch { get; set; }
}
