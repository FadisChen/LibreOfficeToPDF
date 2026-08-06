namespace LibreOfficeToPdf.Services;

public sealed class LibreOfficeConversionException : Exception
{
    public LibreOfficeConversionException(string message) : base(message) { }
    public LibreOfficeConversionException(string message, Exception inner) : base(message, inner) { }
}
