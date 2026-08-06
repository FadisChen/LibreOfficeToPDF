using LibreOfficeToPdf.Options;
using LibreOfficeToPdf.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.Configure<LibreOfficeOptions>(builder.Configuration.GetSection("LibreOffice"));
builder.Services.Configure<JobQueueOptions>(builder.Configuration.GetSection("JobQueue"));

var storageConfig = builder.Configuration.GetSection("Storage").Get<StorageOptions>() ?? new StorageOptions();
string contentRoot = builder.Environment.ContentRootPath;
var appPaths = new AppPaths(
    TemplatePath: Path.GetFullPath(Path.Combine(contentRoot, storageConfig.TemplatePath)),
    OutputStoragePath: Path.GetFullPath(Path.Combine(contentRoot, storageConfig.OutputStoragePath)),
    TempWorkingPath: Path.GetFullPath(Path.Combine(contentRoot, storageConfig.TempWorkingPath))
);
Directory.CreateDirectory(appPaths.OutputStoragePath);
Directory.CreateDirectory(appPaths.TempWorkingPath);

// Fail fast on misconfiguration rather than failing on the first user request.
if (!File.Exists(appPaths.TemplatePath))
    throw new InvalidOperationException($"ODT template not found at startup: {appPaths.TemplatePath}");

var loOptions = builder.Configuration.GetSection("LibreOffice").Get<LibreOfficeOptions>() ?? new LibreOfficeOptions();
if (!File.Exists(loOptions.ExecutablePath))
    throw new InvalidOperationException($"LibreOffice executable not found at configured path: {loOptions.ExecutablePath}. Check LibreOffice:ExecutablePath in appsettings.json.");

builder.Services.AddSingleton(appPaths);
builder.Services.AddSingleton<ILibreOfficeConverter, LibreOfficeConverter>();
builder.Services.AddTransient<IOdtMergeService, OdtMergeService>();
builder.Services.AddSingleton<IJobStore, InMemoryJobStore>();
builder.Services.AddSingleton<IPdfJobQueue, PdfJobQueue>();
builder.Services.AddHostedService<JobProcessingWorker>();
builder.Services.AddHostedService<JobCleanupWorker>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
