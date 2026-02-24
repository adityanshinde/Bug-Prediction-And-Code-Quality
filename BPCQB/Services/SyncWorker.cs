using Microsoft.Extensions.Hosting;

public class SyncWorker : BackgroundService
{
    private readonly ILogger<SyncWorker> _logger;
    private readonly IBackgroundTaskQueue _queue;
    private readonly IServiceProvider _services;

    public SyncWorker(IBackgroundTaskQueue queue, IServiceProvider services, ILogger<SyncWorker> logger)
    {
        _queue = queue;
        _services = services;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("SyncWorker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            SyncJob job;
            try
            {
                job = await _queue.DequeueAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            try
            {
                // Persist job record and get id
                int jobId = await _queue.InsertJobRecordAsync(job.ProjectKey, job.Branch);
                await _queue.MarkJobStartedAsync(jobId);

                using var scope = _services.CreateScope();
                var projectRepo = scope.ServiceProvider.GetRequiredService<IProjectRepository>();
                var scanRepo = scope.ServiceProvider.GetRequiredService<IScanRepository>();
                var sonar = scope.ServiceProvider.GetRequiredService<ISonarService>();
                var ado = scope.ServiceProvider.GetRequiredService<AdoHelper>();
                var riskService = scope.ServiceProvider.GetRequiredService<RiskService>();
                var logger = scope.ServiceProvider.GetRequiredService<ILogger<ScansController>>();

                // replicate the synchronous sync logic but in a background scope
                var project = await projectRepo.GetProjectByKeyAsync(job.ProjectKey);
                if (project == null)
                {
                    logger.LogWarning("Skipping sync: project not found {ProjectKey}", job.ProjectKey);
                    await _queue.MarkJobCompletedAsync(jobId, "FAILED", "Project not found");
                    continue;
                }

                using var conn = ado.GetConnection();
                await conn.OpenAsync();
                using var tx = conn.BeginTransaction();

                int scanId = await scanRepo.InsertScanAsync(project.ProjectId, job.Branch ?? "main", tx);

                try
                {
                    // measures
                    var requiredMetrics = "bugs,vulnerabilities,code_smells,coverage,duplicated_lines_density,ncloc";
                    var rawMeasures = await sonar.GetMeasureComponentRawAsync(project.ProjectKey, requiredMetrics, job.Branch);
                    var json = System.Text.Json.JsonDocument.Parse(rawMeasures);

                    var metricsDict = new Dictionary<string, double>();
                    if (json.RootElement.TryGetProperty("component", out var comp))
                    {
                        if (comp.TryGetProperty("measures", out var measures))
                        {
                            foreach (var m in measures.EnumerateArray())
                            {
                                var key = m.GetProperty("metric").GetString();
                                double val = 0;
                                if (m.TryGetProperty("value", out var v))
                                {
                                    double.TryParse(v.GetString(), out val);
                                }

                                metricsDict[key ?? ""] = val;
                                await scanRepo.InsertScanMetricAsync(scanId, key ?? "", val, tx);
                            }
                        }
                    }

                    // quality gate
                    var rawQg = await sonar.GetQualityGateRawAsync(project.ProjectKey, job.Branch);
                    await scanRepo.InsertQualityGateAsync(scanId, "UNKNOWN", false, rawQg, tx);

                    // issues
                    var rawIssues = await sonar.GetIssuesRawAsync(project.ProjectKey, job.Branch, ps: 500, p: 1);
                    var issuesJson = System.Text.Json.JsonDocument.Parse(rawIssues);
                    if (issuesJson.RootElement.TryGetProperty("issues", out var issues))
                    {
                        foreach (var issue in issues.EnumerateArray())
                        {
                            var key = issue.GetProperty("key").GetString();
                            var severity = issue.GetProperty("severity").GetString();
                            var type = issue.GetProperty("type").GetString();
                            var component = issue.TryGetProperty("component", out var c) ? c.GetString() : null;
                            var message = issue.TryGetProperty("message", out var m) ? m.GetString() : null;

                            await scanRepo.InsertIssueSnapshotAsync(scanId, key ?? "", severity ?? "", type ?? "", component, message, tx);
                        }
                    }

                    // risk
                    var (score, level) = riskService.CalculateRisk(metricsDict);
                    await scanRepo.InsertRiskScoreAsync(scanId, score, level, tx);

                    await scanRepo.UpdateScanStatusAsync(scanId, "SUCCESS", tx);

                    tx.Commit();
                    logger.LogInformation("Sync completed for project {ProjectKey} scanId={ScanId}", project.ProjectKey, scanId);

                    await _queue.MarkJobCompletedAsync(jobId, "SUCCESS", null);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Background sync failed for project {ProjectKey}", project.ProjectKey);
                    try { tx.Rollback(); } catch { }
                    try { await scanRepo.UpdateScanStatusAsync(scanId, "FAILED"); } catch { }
                    await _queue.MarkJobCompletedAsync(jobId, "FAILED", ex.Message);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Processing job failed.");
            }
        }

        _logger.LogInformation("SyncWorker stopping.");
    }
}
