using Microsoft.Extensions.Logging;

namespace Gears.Data.Csv;

/// <summary>
/// A data source over a CSV file loaded into an in-memory <see cref="CsvDatabaseWrapper{TRecord}"/>.
/// Records are keyed by a generated <see cref="Key"/>; changes stay in memory until written out
/// with <see cref="SaveNewFile"/>.
/// </summary>
/// <typeparam name="TRecord">The record type stored in the file.</typeparam>
[DataSourceProvider(DataSourceProvider.Csv)]
public class CsvDataSource<TRecord> : DataSource<TRecord, Key>,
    ICsvDataSource, IDataSource
    where TRecord : IRecord
{
    private readonly CsvConnectionString _connectionString;
    private readonly CsvDatabaseWrapper<TRecord> db;

    /// <summary>
    /// Initializes a new instance of the <see cref="CsvDataSource{TRecord}"/> class.
    /// </summary>
    /// <param name="settings">The settings; <see cref="DataSourceSettings.ConnectionString"/> identifies the CSV file.</param>
    /// <param name="logger">The logger used by the data source.</param>
    /// <param name="database">The in-memory database holding the file's records.</param>
    public CsvDataSource(DatabaseSettings settings, ILogger logger, CsvDatabaseWrapper<TRecord> database) : base(logger)
    {
        _connectionString = new CsvConnectionString(settings.ConnectionString);
        // ReadOnly is DataAccessType's default value, so read-write has to be set explicitly.
        AccessType = _connectionString.IsReadOnly ? DataAccessType.ReadOnly : DataAccessType.ReadWrite;
        db = database;
    }

    /// <inheritdoc/>
    public IFileConnectionString ConnectionString => _connectionString;

    /// <summary>
    /// Writes the in-memory records to a CSV file, replacing any existing file.
    /// </summary>
    /// <param name="filePath">The path to write to.</param>
    /// <returns>The written file.</returns>
    public FileInfo SaveNewFile(string filePath)
        => db.SaveToFile(filePath);

    /// <summary>
    /// Does nothing: the in-memory database is shared across data source instances and outlives them.
    /// </summary>
    public override void Dispose()
    {
    }

    /// <inheritdoc/>
    public string GetConnectionString()
        => ConnectionString.ConnectionString;

    /// <summary>Whether the CSV file exists.</summary>
    public override bool TestConnection()
        => ConnectionString.Exists;

    /// <inheritdoc cref="TestConnection"/>
    public override Task<bool> TestConnectionAsync(CancellationToken token = default)
        => Task.FromResult(ConnectionString.Exists);

    /// <inheritdoc/>
    public override IQueryable<T> AsQueryable<T>()
        => db.AsQueryable().Cast<T>();

    /// <inheritdoc/>
    public override void Delete<T>(Key id)
        => WriteTransaction(t => t.Delete(id.ToHexString()));

    /// <inheritdoc/>
    public override void Delete<T>(T record)
        => WriteTransaction(t => t.Delete(record.Id));

    /// <inheritdoc/>
    public override void Delete<T>(IEnumerable<T> records)
    {
        WriteTransaction(t =>
        {
            foreach (var record in records)
                t.Delete(record.Id);
        });
    }

    /// <inheritdoc/>
    public override void Delete<T>(IEnumerable<Key> ids)
    {
        WriteTransaction(t =>
        {
            foreach (var id in ids)
                t.Delete(id.ToHexString());
        });
    }

    /// <inheritdoc/>
    public override T Fetch<T>(Key id)
    {
        var rec = db.ReadOneTransaction(t => t.TryGet(id.ToHexString(), out var r) ? r : default);
        return rec as T ?? throw new RecordNotFoundException(typeof(T), id);
    }

    /// <summary>Inserts a record under a newly generated key.</summary>
    /// <inheritdoc/>
    public override T Insert<T>(T record)
    {
        WriteTransaction(t =>
        {
            record.Id = Key.NewKey();
            UpdateTimeStamps(record, true);
            t.Set(record.Id, record);
        });
        return record;
    }

    /// <summary>Inserts each record under a newly generated key.</summary>
    /// <inheritdoc/>
    public override int Insert<T>(IEnumerable<T> records)
    {
        int count = 0;
        WriteTransaction(t =>
        {
            foreach (var record in records)
            {
                UpdateTimeStamps(record, true);
                record.Id = Key.NewKey();
                t.Set(record.Id, record);
                count++;
            }
        });
        return count;
    }

    /// <summary>
    /// Replaces the stored record with the same key; a record whose key isn't stored yet is
    /// inserted under a newly generated key instead.
    /// </summary>
    /// <inheritdoc/>
    public override T Update<T>(T record)
    {
        WriteTransaction(t => Write(t, record));
        return record;
    }

    /// <summary>
    /// Replaces each stored record with the same key; records whose key isn't stored yet are
    /// inserted under a newly generated key instead.
    /// </summary>
    /// <inheritdoc/>
    public override int Update<T>(IEnumerable<T> records)
    {
        int count = 0;
        WriteTransaction(t =>
        {
            foreach (var record in records)
            {
                Write(t, record);
                count++;
            }
        });
        return count;
    }

    /// <summary>Same as <see cref="Update{T}(T)"/>.</summary>
    /// <inheritdoc/>
    public override T Upsert<T>(T record)
        => Update(record);

    /// <summary>Same as <see cref="Update{T}(IEnumerable{T})"/>.</summary>
    /// <inheritdoc/>
    public override int Upsert<T>(IEnumerable<T> records)
        => Update(records);

    /// <inheritdoc/>
    public override Task<T> InsertAsync<T>(T record, CancellationToken token = default)
        => Task.Run(() => Insert(record), token);
    /// <inheritdoc/>
    public override Task<int> InsertAsync<T>(IEnumerable<T> records, CancellationToken token = default)
        => Task.Run(() => Insert(records), token);
    /// <inheritdoc/>
    public override Task DeleteAsync<T>(Key id, CancellationToken token = default)
        => Task.Run(() => Delete<T>(id), token);
    /// <inheritdoc/>
    public override Task DeleteAsync<T>(IEnumerable<Key> ids, CancellationToken token = default)
        => Task.Run(() => Delete<T>(ids), token);
    /// <inheritdoc/>
    public override Task DeleteAsync<T>(T record, CancellationToken token = default)
        => Task.Run(() => Delete(record), token);
    /// <inheritdoc/>
    public override Task DeleteAsync<T>(IEnumerable<T> records, CancellationToken token = default)
        => Task.Run(() => Delete(records), token);
    /// <inheritdoc/>
    public override Task<T> FetchAsync<T>(Key id, CancellationToken token = default)
        => Task.Run(() => Fetch<T>(id), token);
    /// <inheritdoc/>
    public override Task<T> UpsertAsync<T>(T record, CancellationToken token = default)
        => Task.Run(() => Upsert(record), token);
    /// <inheritdoc/>
    public override Task<int> UpsertAsync<T>(IEnumerable<T> records, CancellationToken token = default)
        => Task.Run(() => Upsert(records), token);
    /// <inheritdoc/>
    public override Task<T> UpdateAsync<T>(T record, CancellationToken token = default)
        => Task.Run(() => Update(record), token);
    /// <inheritdoc/>
    public override Task<int> UpdateAsync<T>(IEnumerable<T> records, CancellationToken token = default)
        => Task.Run(() => Update(records), token);

    /// <summary>
    /// Runs a write against the records table.
    /// </summary>
    /// <exception cref="ReadOnlyDataSourceException">The file was opened with <c>ReadOnly=true</c>.</exception>
    private void WriteTransaction(Action<StereoDB.CSharp.IReadWriteTable<string, TRecord>> action,
        [System.Runtime.CompilerServices.CallerMemberName] string caller = "")
    {
        if (AccessType == DataAccessType.ReadOnly)
            throw new ReadOnlyDataSourceException($"CSV file {_connectionString.File.FullName} was opened read-only and can't perform '{caller}'.");
        db.WriteTransaction(action);
    }

    /// <summary>
    /// Stores <paramref name="record"/> under its key if that key is already stored, otherwise
    /// assigns it a new key and stores it as a new record.
    /// </summary>
    private void Write<T>(StereoDB.CSharp.IReadWriteTable<string, TRecord> table, T record) where T : class, TRecord
    {
        if (!record.IdIsNull() && table.TryGet(record.Id, out _))
        {
            UpdateTimeStamps(record);
        }
        else
        {
            record.Id = Key.NewKey();
            UpdateTimeStamps(record, true);
        }
        table.Set(record.Id, record);
    }
}

/// <summary>
/// A data source backed by a CSV file.
/// </summary>
public interface ICsvDataSource : IDataFileSource
{
}
