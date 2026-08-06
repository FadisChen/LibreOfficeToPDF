using LibreOfficeToPdf.Options;
using Microsoft.Extensions.Options;

namespace LibreOfficeToPdf.Services;

public sealed class JobProcessingWorker : BackgroundService
{
    private readonly IPdfJobQueue _queue;
    private readonly IJobStore _jobStore;
    private readonly IOdtMergeService _mergeService;
    private readonly ILibreOfficeConverter _converter;
    private readonly AppPaths _appPaths;
    private readonly LibreOfficeOptions _loOptions;
    private readonly ILogger<JobProcessingWorker> _logger;

    public JobProcessingWorker(
        IPdfJobQueue queue,
        IJobStore jobStore,
        IOdtMergeService mergeService,
        ILibreOfficeConverter converter,
        AppPaths appPaths,
        IOptions<LibreOfficeOptions> loOptions,
        ILogger<JobProcessingWorker> logger)
    {
        _queue = queue;
        _jobStore = jobStore;
        _mergeService = mergeService;
        _converter = converter;
        _appPaths = appPaths;
        _loOptions = loOptions.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        int workerCount = Math.Max(1, _loOptions.MaxConcurrentConversions);
        var loops = Enumerable.Range(0, workerCount).Select(_ => RunLoopAsync(stoppingToken));
        try
        {
            await Task.WhenAll(loops);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        await foreach (var request in _queue.ReadAllAsync(ct))
        {
            await ProcessAsync(request, ct);
        }
    }

    private async Task ProcessAsync(PdfJobRequest request, CancellationToken ct)
    {
        _jobStore.MarkProcessing(request.JobId);
        string requestTempDir = Path.Combine(_appPaths.TempWorkingPath, request.JobId);
        Directory.CreateDirectory(requestTempDir);
        string mergedOdtPath = Path.Combine(requestTempDir, "merged.odt");

        try
        {
            var fieldValues = new Dictionary<string, string>
            {
                ["Name"] = request.Name,
                ["IDNo"] = request.IDNo,
                ["Date"] = request.ApplyDate.ToString("yyyy/MM/dd"),
                ["Reason"] = request.Reason
            };

            await _mergeService.MergeAsync(_appPaths.TemplatePath, mergedOdtPath, fieldValues, ct);
            string producedPdfPath = await _converter.ConvertToPdfAsync(mergedOdtPath, requestTempDir, ct);

            string fileName = $"{DateTime.Now:yyyyMMddHHmmss}_{request.JobId}.pdf";
            string persistedPdfPath = Path.Combine(_appPaths.OutputStoragePath, fileName);
            System.IO.File.Copy(producedPdfPath, persistedPdfPath, overwrite: false);

            _jobStore.MarkCompleted(request.JobId, fileName);
        }
        catch (LibreOfficeConversionException ex)
        {
            _logger.LogError(ex, "PDF conversion failed for job {JobId}", request.JobId);
            _jobStore.MarkFailed(request.JobId, "PDF 產生失敗，請稍後再試。若問題持續發生請聯絡管理員。");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error generating PDF for job {JobId}", request.JobId);
            _jobStore.MarkFailed(request.JobId, "系統發生未預期的錯誤，請稍後再試。");
        }
        finally
        {
            try { if (Directory.Exists(requestTempDir)) Directory.Delete(requestTempDir, recursive: true); }
            catch (Exception ex) { _logger.LogWarning(ex, "Failed to clean up temp directory {Path}", requestTempDir); }
        }
    }
}
