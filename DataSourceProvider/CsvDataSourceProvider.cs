using Microsoft.Extensions.Logging;

namespace Gears.Data.Csv;

/// <summary>
/// The data source provider for CSV files.
/// </summary>
/// <typeparam name="TRecord">The record type stored in the file.</typeparam>
[DataSourceProvider(DataSourceProvider.Csv)]
public class CsvDataSourceProvider<TRecord> : DataSourceProvider<CsvDataSource<TRecord>, TRecord, Key>
    where TRecord : class, IRecord
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CsvDataSourceProvider{TRecord}"/> class.
    /// </summary>
    /// <param name="logger">The logger used by the provider.</param>
    /// <param name="contextFactory">The factory used to open data source instances.</param>
    public CsvDataSourceProvider(ILogger logger, IDataSourceFactory contextFactory) : base(logger, contextFactory)
    {
    }

    /// <summary>Not supported: the CSV provider has no file store.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override IFileStore OpenFileStore()
        => throw new NotSupportedException(CsvDataSourceFactory.NoFileStore);
}
