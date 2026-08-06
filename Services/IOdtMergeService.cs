namespace LibreOfficeToPdf.Services;

public interface IOdtMergeService
{
    Task MergeAsync(string templatePath, string outputOdtPath,
        IReadOnlyDictionary<string, string> fieldValues, CancellationToken cancellationToken = default);
}
