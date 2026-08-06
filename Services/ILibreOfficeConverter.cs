namespace LibreOfficeToPdf.Services;

public interface ILibreOfficeConverter
{
    Task<string> ConvertToPdfAsync(string inputOdtPath, string outputDirectory, CancellationToken cancellationToken = default);
}
