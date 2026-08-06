using LibreOfficeToPdf.Models;
using LibreOfficeToPdf.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LibreOfficeToPdf.Pages;

public class IndexModel : PageModel
{
    private readonly IJobStore _jobStore;
    private readonly IPdfJobQueue _jobQueue;

    [BindProperty]
    public ApplicationFormInputModel Input { get; set; } = new();

    public IndexModel(IJobStore jobStore, IPdfJobQueue jobQueue)
    {
        _jobStore = jobStore;
        _jobQueue = jobQueue;
    }

    public void OnGet()
    {
    }

    public IActionResult OnPost()
    {
        if (!ModelState.IsValid)
            return Page();

        string jobId = Guid.NewGuid().ToString("N");
        var request = new PdfJobRequest(
            jobId, Input.Name, Input.IDNo.Trim().ToUpperInvariant(), Input.ApplyDate, Input.Reason);

        _jobStore.CreateQueued(jobId);

        if (!_jobQueue.TryEnqueue(request))
        {
            _jobStore.Remove(jobId);
            ModelState.AddModelError(string.Empty, "目前系統忙碌，請稍後再試一次。");
            return Page();
        }

        return RedirectToPage("/Status", new { jobId });
    }
}
