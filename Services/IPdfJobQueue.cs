namespace LibreOfficeToPdf.Services;

public interface IPdfJobQueue
{
    bool TryEnqueue(PdfJobRequest request);
    IAsyncEnumerable<PdfJobRequest> ReadAllAsync(CancellationToken cancellationToken);
}
