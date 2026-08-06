using System.Diagnostics;
using System.Text;
using LibreOfficeToPdf.Options;
using Microsoft.Extensions.Options;

namespace LibreOfficeToPdf.Services;

public sealed class LibreOfficeConverter : ILibreOfficeConverter, IDisposable
{
    private readonly SemaphoreSlim _semaphore;
    private readonly LibreOfficeOptions _options;
    private readonly ILogger<LibreOfficeConverter> _logger;

    public LibreOfficeConverter(IOptions<LibreOfficeOptions> options, ILogger<LibreOfficeConverter> logger)
    {
        _options = options.Value;
        _logger = logger;
        _semaphore = new SemaphoreSlim(_options.MaxConcurrentConversions, _options.MaxConcurrentConversions);
    }

    public async Task<string> ConvertToPdfAsync(string inputOdtPath, string outputDirectory, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(inputOdtPath))
            throw new FileNotFoundException("Merged ODT file not found for conversion.", inputOdtPath);

        Directory.CreateDirectory(outputDirectory);
        string profileDir = Path.Combine(outputDirectory, "profile");
        Directory.CreateDirectory(profileDir);

        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = _options.ExecutablePath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            startInfo.ArgumentList.Add("--headless");
            startInfo.ArgumentList.Add("--norestore");
            startInfo.ArgumentList.Add("--convert-to");
            startInfo.ArgumentList.Add("pdf:writer_pdf_Export");
            startInfo.ArgumentList.Add("--outdir");
            startInfo.ArgumentList.Add(outputDirectory);
            startInfo.ArgumentList.Add($"-env:UserInstallation=file:///{profileDir.Replace('\\', '/')}");
            startInfo.ArgumentList.Add(inputOdtPath);

            using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            var stdOut = new StringBuilder();
            var stdErr = new StringBuilder();
            process.OutputDataReceived += (_, e) => { if (e.Data is not null) stdOut.AppendLine(e.Data); };
            process.ErrorDataReceived += (_, e) => { if (e.Data is not null) stdErr.AppendLine(e.Data); };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(_options.ConversionTimeoutSeconds));

            try
            {
                await process.WaitForExitAsync(timeoutCts.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError("LibreOffice conversion timed out after {Timeout}s for {Input}", _options.ConversionTimeoutSeconds, inputOdtPath);
                TryKill(process);
                throw new LibreOfficeConversionException($"PDF 轉換逾時（超過 {_options.ConversionTimeoutSeconds} 秒），請稍後再試。");
            }

            if (process.ExitCode != 0)
            {
                _logger.LogError("soffice exited with code {Code}. stdout={StdOut} stderr={StdErr}", process.ExitCode, stdOut, stdErr);
                throw new LibreOfficeConversionException($"PDF 轉換失敗（LibreOffice 結束碼 {process.ExitCode}）。");
            }

            string expectedPdfName = Path.GetFileNameWithoutExtension(inputOdtPath) + ".pdf";
            string producedPdfPath = Path.Combine(outputDirectory, expectedPdfName);
            if (!File.Exists(producedPdfPath))
            {
                _logger.LogError("Expected PDF not found at {Path}. stdout={StdOut} stderr={StdErr}", producedPdfPath, stdOut, stdErr);
                throw new LibreOfficeConversionException("PDF 轉換未產生預期的輸出檔案。");
            }

            return producedPdfPath;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private static void TryKill(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch { /* best-effort */ }
    }

    public void Dispose() => _semaphore.Dispose();
}
