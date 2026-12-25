using Csv;

namespace Gears.Data.Csv;

/// <summary>
/// CSV provider options: database settings plus the action that configures the
/// <see cref="CsvOptions"/> used to read the file.
/// </summary>
public class CsvDataSourceOptions : DataSourceProviderOptions<DatabaseSettings, CsvOptions>
{
}
