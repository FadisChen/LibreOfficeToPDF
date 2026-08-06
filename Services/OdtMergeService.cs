using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace LibreOfficeToPdf.Services;

public sealed partial class OdtMergeService : IOdtMergeService
{
    private readonly ILogger<OdtMergeService> _logger;

    public OdtMergeService(ILogger<OdtMergeService> logger)
    {
        _logger = logger;
    }

    public async Task MergeAsync(string templatePath, string outputOdtPath,
        IReadOnlyDictionary<string, string> fieldValues, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(templatePath))
            throw new FileNotFoundException("ODT template not found.", templatePath);

        File.Copy(templatePath, outputOdtPath, overwrite: true);

        try
        {
            using var archive = ZipFile.Open(outputOdtPath, ZipArchiveMode.Update);
            var entry = archive.GetEntry("content.xml")
                ?? throw new InvalidDataException("content.xml entry not found in ODT template; template may be corrupt.");

            string xml;
            using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
            {
                xml = await reader.ReadToEndAsync(cancellationToken);
            }

            xml = PlaceholderPattern().Replace(xml, match =>
            {
                string key = match.Groups["key"].Value;
                if (fieldValues.TryGetValue(key, out var value))
                    return EscapeXmlText(value);

                _logger.LogWarning("Unrecognized placeholder ${{{Key}}} found in template; left unsubstituted.", key);
                return match.Value;
            });

            entry.Delete();
            var newEntry = archive.CreateEntry("content.xml", CompressionLevel.Optimal);
            using var writer = new StreamWriter(newEntry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            await writer.WriteAsync(xml);
        }
        catch
        {
            TryDelete(outputOdtPath);
            throw;
        }
    }

    private static string EscapeXmlText(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&apos;");
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch { /* best-effort cleanup */ }
    }

    [GeneratedRegex(@"\$\{(?<key>[A-Za-z0-9_]+)\}")]
    private static partial Regex PlaceholderPattern();
}
