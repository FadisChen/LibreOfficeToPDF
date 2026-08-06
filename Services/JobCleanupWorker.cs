using LibreOfficeToPdf.Options;
using Microsoft.Extensions.Options;

namespace LibreOfficeToPdf.Services;

public sealed class JobCleanupWorker : BackgroundService
{
    private readonly IJobStore _jobStore;
    private readonly JobQueueOptions _options;
    private readonly ILogger<JobCleanupWorker> _logger;

    public JobCleanupWorker(IJobStore jobStore, IOptions<JobQueueOptions> options, ILogger<JobCleanupWorker> logger)
    {
        _jobStore = jobStore;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(_options.CleanupIntervalMinutes));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                CleanupExpiredJobs();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private void CleanupExpiredJobs()
    {
        var cutoff = DateTimeOffset.UtcNow.AddHours(-_options.JobRetentionHours);
        int removed = 0;
        foreach (var job in _jobStore.Snapshot())
        {
            bool isFinished = job.Status is JobStatus.Completed or JobStatus.Failed;
            if (isFinished && job.UpdatedAtUtc < cutoff)
            {
                _jobStore.Remove(job.JobId);
                removed++;
            }
        }

        if (removed > 0)
            _logger.LogInformation("Cleaned up {Count} expired job records.", removed);
    }
}
