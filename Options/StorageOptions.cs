namespace LibreOfficeToPdf.Options;

public sealed class StorageOptions
{
    public string TemplatePath { get; set; } = "Templates/ApplicationTemplate.odt";
    public string OutputStoragePath { get; set; } = "App_Data/GeneratedPdfs";
    public string TempWorkingPath { get; set; } = "App_Data/Temp";
}
