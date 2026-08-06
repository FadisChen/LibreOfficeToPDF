namespace LibreOfficeToPdf.Services;

public enum JobStatus { Queued, Processing, Completed, Failed }

public sealed record JobRecord(
    string JobId,
    JobStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    string? ResultFileName,
    string? ErrorMessage);

public sealed record PdfJobRequest(string JobId, string Name, string IDNo, DateTime ApplyDate, string Reason);
