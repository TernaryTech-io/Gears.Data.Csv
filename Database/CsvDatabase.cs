using Csv;
using StereoDB;
using StereoDB.CSharp;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Gears.Data.Conversion;
using Gears.Data.Conversion.Providers;

namespace Gears.Data.Csv;

/// <summary>
/// An in-memory database for interacting with CSV data. Loads every row of the file into a
/// StereoDB table keyed by a generated <see cref="Key"/> (as a hex string), and can write the
/// records back out to a CSV file.
/// </summary>
/// <typeparam name="TRecord">The record type each row maps to.</typeparam>
/// <remarks>
/// Columns are mapped to properties carrying a <see cref="DbColumnAttribute"/>, by
/// <see cref="DbColumnAttribute.Order"/> (column index) when set, otherwise by
/// <see cref="DbColumnAttribute.Name"/> (header name). Values are converted with the property's
/// <see cref="DbHasConversionAttribute"/> provider, or a default <see cref="DataTypeConversionProvider"/>.
/// </remarks>
public class CsvDatabaseWrapper<TRecord>
    where TRecord : IRecord
{
    private readonly object _lock = new();
    private readonly IStereoDb<CsvDatabase<TRecord>> db;
    private readonly CsvOptions _options;
    private readonly FileInfo _file;
    private readonly NamingSettings _naming;

    /// <summary>
    /// The header row written by <see cref="SaveToFile"/>: for each <see cref="DbColumnAttribute"/>
    /// property, its <see cref="DbColumnAttribute.Name"/>, else the property name with
    /// <see cref="NamingSettings.ColumnCasing"/> applied. Files saved this way map back by name.
    /// </summary>
    public List<string> Headers = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="CsvDatabaseWrapper{TRecord}"/> class and
    /// loads <paramref name="file"/> into memory.
    /// </summary>
    /// <param name="file">The CSV file to load.</param>
    /// <param name="options">Options for reading the file.</param>
    /// <param name="naming">How saved header names are derived; defaults to property names as-is.</param>
    public CsvDatabaseWrapper(FileInfo file, CsvOptions options, NamingSettings? naming = null)
    {
        db = StereoDb.Create(new CsvDatabase<TRecord>(), new StereoDbSettings(true));
        _file = file;
        _options = options;
        _naming = naming ?? new NamingSettings();
        Headers = typeof(TRecord)
            .GetProperties()
            .Where(p => p.GetCustomAttribute<DbColumnAttribute>() != null)
            .Select(HeaderName).ToList();
        PopulateDatabase();
    }

    /// <summary>
    /// Reads the CSV file and adds a record for every row, each under a newly generated key.
    /// Rows are converted in parallel.
    /// </summary>
    public void PopulateDatabase()
    {
        lock (_lock)
        {
            var lines = CsvReader.ReadFromText(File.ReadAllText(_file.FullName), _options);
            // A generated unique key (rather than a sequential int/long) lets rows be loaded in parallel.
            var chunks = lines.Chunk(2000);
            var options = new ParallelOptions
            {
                MaxDegreeOfParallelism = Environment.ProcessorCount * 2
            };
            try
            {
                Parallel.ForEach(chunks, options, chunk =>
                {
                    Parallel.ForEach(chunk, options, line =>
                    {
                        var record = ToRecord(line);
                        var key = Key.NewKey();
                        record.Id = key;
                        db.WriteTransaction(ctx =>
                        {
                            var records = ctx.UseTable(ctx.Schema.Records);
                            records.Set(key, record);
                        });
                    });
                });
            }
            catch (AggregateException ex) when (ex.Flatten().InnerExceptions.FirstOrDefault() is CsvFormatException format)
            {
                // Report the conversion error itself, not the parallel loop's wrapper.
                ExceptionDispatchInfo.Throw(format);
            }
        }
    }

    /// <summary>
    /// Runs <paramref name="action"/> against the records table in a write transaction.
    /// </summary>
    public void WriteTransaction(Action<IReadWriteTable<string, TRecord>> action)
    {
        lock (_lock)
        {
            db.WriteTransaction(ctx =>
            {
                var records = ctx.UseTable(ctx.Schema.Records);
                action(records);
            });
        }
    }

    /// <summary>
    /// Returns a queryable snapshot of every record.
    /// </summary>
    public IQueryable<TRecord> AsQueryable()
    {
        lock (_lock)
        {
            return db.ReadTransaction(ctx =>
            {
                var records = ctx.UseTable(ctx.Schema.Records);
                return records.GetAll().AsQueryable();
            });
        }
    }

    /// <summary>
    /// Runs <paramref name="action"/> against the records table in a read transaction.
    /// </summary>
    public IEnumerable<TRecord>? ReadManyTransaction(Func<IReadOnlyTable<string, TRecord>, IEnumerable<TRecord>?> action)
    {
        lock (_lock)
        {
            return db.ReadTransaction(ctx =>
            {
                var records = ctx.UseTable(ctx.Schema.Records);
                return action(records);
            });
        }
    }

    /// <summary>
    /// Runs <paramref name="action"/> against the records table in a read transaction.
    /// </summary>
    public TRecord? ReadOneTransaction(Func<IReadOnlyTable<string, TRecord>, TRecord?> action)
    {
        lock (_lock)
        {
            return db.ReadTransaction(ctx =>
            {
                var records = ctx.UseTable(ctx.Schema.Records);
                return action(records);
            });
        }
    }

    /// <summary>
    /// Creates a record from a CSV row. Blank values leave the property at its default.
    /// </summary>
    /// <exception cref="CsvFormatException">A non-empty value couldn't be converted to its property's type.</exception>
    internal TRecord ToRecord(ICsvLine _this)
    {
        var instance = Activator.CreateInstance<TRecord>();
        foreach (var prop in typeof(TRecord).GetProperties())
        {
            var att = prop.GetCustomAttribute<DbColumnAttribute>();
            if (att == null)
                continue;
            if (att.Order > -1)
            {
                SetValue(instance, prop, _this[att.Order], att.Name ?? $"#{att.Order}", _this.Index);
                continue;
            }
            var header = att.Name;
            if (header != null && _this.HasColumn(header))
                SetValue(instance, prop, _this[header], header, _this.Index);
        }
        return instance;

        // A DbHasConversion converter wins; otherwise the property's ConversionProvider (or the
        // default provider) parses the text.
        static void SetValue(TRecord instance, PropertyInfo prop, string? value, string column, int line)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;
            var converter = prop.GetCustomAttribute<DbHasConversionAttribute>()?.ToDataTypeConverter();
            if (converter != null)
            {
                prop.SetValue(instance, converter.ConvertFromProvider(value));
                return;
            }
            if (prop.PropertyType == typeof(string))
            {
                prop.SetValue(instance, value);
                return;
            }
            var provider = prop.GetCustomAttribute<ConversionProviderAttribute>()?.GetConversionProvider()
                ?? new DataTypeConversionProvider();
            if (!provider.TryParse(value, prop.PropertyType, out var result) || result == null)
                throw new CsvFormatException(
                    $"Line {line}, column '{column}': '{value}' can't be converted to {prop.PropertyType.Name} ({prop.Name}).",
                    provider.Exception);
            prop.SetValue(instance, result);
        }
    }

    /// <summary>
    /// Writes every record to a CSV file with <see cref="Headers"/> as the header row,
    /// replacing any existing file.
    /// </summary>
    /// <param name="filePath">The path to write to.</param>
    /// <returns>The written file.</returns>
    internal FileInfo SaveToFile(string filePath)
    {
        lock (_lock)
        {
            var recs = db.ReadTransaction(ctx =>
            {
                var records = ctx.UseTable(ctx.Schema.Records);
                return records.GetAll().ToList();
            });
            var rows = recs.Select(ToRow).ToList();
            var csv = CsvWriter.WriteToText(Headers.ToArray(), rows, ',', false);
            File.WriteAllText(filePath, csv);
        }
        return new FileInfo(filePath);
    }

    /// <summary>
    /// The header name a property is saved under (see <see cref="Headers"/>).
    /// </summary>
    private string HeaderName(PropertyInfo property)
        => _naming.ColumnName(property.Name, property.GetCustomAttribute<DbColumnAttribute>()?.Name);

    /// <summary>
    /// Formats a record as a CSV row, in <see cref="Headers"/> order.
    /// </summary>
    internal string[] ToRow(TRecord _this)
    {
        var row = new List<string>(Headers.Count);
        var props = _this.GetType()
            .GetProperties()
            .Where(p => p.GetCustomAttribute<DbColumnAttribute>() != null)
            .ToList();
        foreach (var h in Headers)
        {
            var p = props.FirstOrDefault(p => HeaderName(p) == h);
            var value = p?.GetValue(_this);
            if (p == null || value == null)
            {
                row.Add(string.Empty);
                continue;
            }
            row.Add(GetValue(_this, p));
        }
        return row.ToArray();
        static string GetValue(TRecord instance, PropertyInfo prop)
        {
            var value = prop.GetValue(instance);
            if (value == null)
                return null;
            var converter = prop.GetCustomAttribute<DbHasConversionAttribute>()?.ToDataTypeConverter();
            var provider = new DataTypeConversionProvider();
            if (converter != null)
            {
                return provider.ToString(converter.ConvertToProvider(value)) ?? string.Empty;
            }
            return provider.ToString(value) ?? string.Empty;
        }
    }
}

/// <summary>
/// The StereoDB schema backing <see cref="CsvDatabaseWrapper{TRecord}"/>: a single table of
/// records keyed by hex-string <see cref="Key"/>.
/// </summary>
/// <typeparam name="TRecord">The record type stored in the table.</typeparam>
public class CsvDatabase<TRecord> : IDbSchema
    where TRecord : IRecord
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CsvDatabase{TRecord}"/> class.
    /// </summary>
    public CsvDatabase()
    {
        Records = StereoDb.CreateTable<string, TRecord>("records");
    }

    /// <summary>The records table.</summary>
    public ITable<string, TRecord> Records { get; }

    /// <inheritdoc/>
    public IEnumerable<ITable> AllTables => [Records];
}
