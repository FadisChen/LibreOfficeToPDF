using System.Diagnostics.CodeAnalysis;

namespace LibreOfficeToPdf.Services;

public interface IJobStore
{
    JobRecord CreateQueued(string jobId);
    bool TryGet(string jobId, [NotNullWhen(true)] out JobRecord? record);
    void MarkProcessing(string jobId);
    void MarkCompleted(string jobId, string resultFileName);
    void MarkFailed(string jobId, string errorMessage);
    IReadOnlyCollection<JobRecord> Snapshot();
    void Remove(string jobId);
}
