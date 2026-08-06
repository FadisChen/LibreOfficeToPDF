namespace LibreOfficeToPdf.Options;

public sealed class LibreOfficeOptions
{
    public string ExecutablePath { get; set; } = @"C:\Program Files\LibreOffice\program\soffice.exe";
    public int MaxConcurrentConversions { get; set; } = 2;
    public int ConversionTimeoutSeconds { get; set; } = 60;
}
