using Csv;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Reflection;

namespace Gears.Data.Csv;

/// <summary>
/// Creates <see cref="CsvDataSource{TRecord}"/> instances. The CSV file is loaded into memory
/// once, on first use, and the same in-memory database is shared by every data source created
/// afterwards.
/// </summary>
public class CsvDataSourceFactory : DataSourceFactory
{
    private object? database;

    /// <summary>
    /// Initializes a new instance of the <see cref="CsvDataSourceFactory"/> class.
    /// </summary>
    /// <param name="sp">The service provider used to resolve dependencies.</param>
    /// <param name="options">The CSV provider options.</param>
    /// <param name="logFactory">The logger factory used to create loggers.</param>
    public CsvDataSourceFactory(IServiceProvider sp, CsvDataSourceOptions options, ILoggerFactory logFactory)
        : base(sp, options, logFactory)
    {
    }

    /// <summary>The CSV provider options.</summary>
    protected CsvDataSourceOptions Options => (CsvDataSourceOptions)ProviderOptions;

    /// <inheritdoc/>
    public override IDataSource OpenDataSource(Type type)
    {
        var logger = LogFactory.CreateLogger(type);
        // Shared so large CSV files aren't reloaded for every data source; memory implications still need testing.
        var db = GetDatabase(type);
        return (IDataSource)ActivatorUtilities.CreateInstance(ServiceProvider, type, [Options.Settings, logger, db]);
    }

    /// <summary>
    /// Returns the shared <see cref="CsvDatabaseWrapper{TRecord}"/>, loading the CSV file on first call.
    /// </summary>
    /// <param name="type">The data source type; its base type's first generic argument is the record type.</param>
    private object GetDatabase(Type type)
    {
        if (database == null)
        {
            var options = new CsvOptions();
            var settings = Options.Settings;
            Options.OptionsAction.Invoke(settings, options);
            var file = new CsvConnectionString(settings.ConnectionString).File;
            var baseType = type.BaseType ?? type;
            var recordType = baseType.GetGenericArguments()[0];
            var genericCsv = typeof(CsvDatabaseWrapper<>).MakeGenericType(recordType);
            // DoNotWrapExceptions, so a bad value in the file surfaces as its CsvFormatException.
            database = Activator.CreateInstance(genericCsv, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DoNotWrapExceptions,
                    null, [file, options, settings.Naming], null)
                ?? throw new Exception("Failed to create csv database");
        }
        return database;
    }

    /// <inheritdoc/>
    public override T OpenDataSource<T>()
        => (T)OpenDataSource(typeof(T));

    /// <summary>Not supported: the CSV provider has no file store.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override IFileStore OpenFileStore(Type type)
        => throw new NotSupportedException(NoFileStore);
    /// <summary>Not supported: the CSV provider has no file store.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override T OpenFileStore<T>()
        => throw new NotSupportedException(NoFileStore);

    /// <summary>Not supported: CSV files have no builder.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override IDataSourceBuilder? CreateBuilder(Type builderType)
        => throw new NotSupportedException(NoBuilder);

    /// <summary>Not supported: CSV files have no builder.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override TBuilder CreateBuilder<TBuilder>()
        => throw new NotSupportedException(NoBuilder);

    internal const string NoFileStore = "The CSV provider has no file store.";
    private const string NoBuilder = "CSV files have no builder: there's no database to create or migrate.";
}
