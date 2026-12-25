namespace Gears.Data.Csv;

/// <summary>
/// Thrown while a CSV file loads when a non-empty value can't be converted to its property's type.
/// </summary>
public class CsvFormatException : TernaryDataException
{
    /// <summary>Initializes a new instance with a message and inner exception.</summary>
    /// <param name="message">The error message, naming the line, column and value.</param>
    /// <param name="innerException">The conversion error, if any.</param>
    public CsvFormatException(string message, Exception? innerException) : base(message, innerException)
    {
    }
}
