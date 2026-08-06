using LibreOfficeToPdf.Options;
using LibreOfficeToPdf.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LibreOfficeToPdf.Pages;

[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class StatusModel : PageModel
{
    private readonly IJobStore _jobStore;
    private readonly AppPaths _appPaths;

    public JobRecord? Job { get; private set; }
    public string JobId { get; private set; } = string.Empty;

    public StatusModel(IJobStore jobStore, AppPaths appPaths)
    {
        _jobStore = jobStore;
        _appPaths = appPaths;
    }

    public IActionResult OnGet(string jobId)
    {
        JobId = jobId;
        if (!_jobStore.TryGet(jobId, out var record))
            return NotFound();

        Job = record;
        return Page();
    }

    public IActionResult OnGetPoll(string jobId)
    {
        if (!_jobStore.TryGet(jobId, out var record))
            return NotFound();

        return new JsonResult(new
        {
            status = record.Status.ToString(),
            fileName = record.ResultFileName,
            error = record.ErrorMessage
        });
    }

    public async Task<IActionResult> OnGetDownloadAsync(string jobId, CancellationToken cancellationToken)
    {
        if (!_jobStore.TryGet(jobId, out var record) || record.Status != JobStatus.Completed || record.ResultFileName is null)
            return NotFound();

        string path = Path.Combine(_appPaths.OutputStoragePath, record.ResultFileName);
        if (!System.IO.File.Exists(path))
            return NotFound();

        byte[] bytes = await System.IO.File.ReadAllBytesAsync(path, cancellationToken);
        return File(bytes, "application/pdf", record.ResultFileName);
    }
}
