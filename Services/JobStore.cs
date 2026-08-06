using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace LibreOfficeToPdf.Services;

public sealed class InMemoryJobStore : IJobStore
{
    private readonly ConcurrentDictionary<string, JobRecord> _jobs = new();

    public JobRecord CreateQueued(string jobId)
    {
        var now = DateTimeOffset.UtcNow;
        var record = new JobRecord(jobId, JobStatus.Queued, now, now, ResultFileName: null, ErrorMessage: null);
        _jobs[jobId] = record;
        return record;
    }

    public bool TryGet(string jobId, [NotNullWhen(true)] out JobRecord? record) => _jobs.TryGetValue(jobId, out record);

    public void MarkProcessing(string jobId) =>
        _jobs.AddOrUpdate(jobId,
            _ => throw new InvalidOperationException($"Job {jobId} not found."),
            (_, existing) => existing with { Status = JobStatus.Processing, UpdatedAtUtc = DateTimeOffset.UtcNow });

    public void MarkCompleted(string jobId, string resultFileName) =>
        _jobs.AddOrUpdate(jobId,
            _ => throw new InvalidOperationException($"Job {jobId} not found."),
            (_, existing) => existing with { Status = JobStatus.Completed, UpdatedAtUtc = DateTimeOffset.UtcNow, ResultFileName = resultFileName });

    public void MarkFailed(string jobId, string errorMessage) =>
        _jobs.AddOrUpdate(jobId,
            _ => throw new InvalidOperationException($"Job {jobId} not found."),
            (_, existing) => existing with { Status = JobStatus.Failed, UpdatedAtUtc = DateTimeOffset.UtcNow, ErrorMessage = errorMessage });

    public IReadOnlyCollection<JobRecord> Snapshot() => _jobs.Values.ToArray();

    public void Remove(string jobId) => _jobs.TryRemove(jobId, out _);
}
