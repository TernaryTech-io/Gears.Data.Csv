# Gears.Data.Csv

CSV file provider for Gears.Framework, built on [Csv](https://www.nuget.org/packages/Csv) for parsing and [StereoDB](https://www.nuget.org/packages/StereoDB) as an in-memory store.

The CSV file is loaded into memory once, on first use, and exposed through the standard Gears.Framework API. Each row gets a generated `Key`. Changes stay in memory until written out with `CsvDataSource<TRecord>.SaveNewFile(path)`.

## Usage

```csharp
services.UseCsvDataSource<ICustomerRecord>(
    s => s.UseConnection("Filename=data/customers.csv;ReadOnly=true"),
    options => options.Separator = ',');   // optional: adjust the Csv library's CsvOptions

// or from appsettings.json (TernaryData:DataSources:Customers):
services.UseCsvDataSource<ICustomerRecord>(configuration, "Customers");
```

`ICustomerRecord` is your record interface (extending `IRecord`).

### Connection string

| Key | Required | Meaning |
| --- | --- | --- |
| `Filename` | yes | Path to the CSV file. |
| `ReadOnly` | no | Open the file read-only. Any value other than `false` enables it. |

### Mapping columns

Only properties with a `[DbColumn]` attribute are mapped:

- `[DbColumn(2)]` reads the column at that zero-based index.
- `[DbColumn("Customer Name")]` reads the column with that header.

Values are converted with Gears.Framework's data type converters. Add `[ConversionProvider(ConversionProviderType = typeof(PercentDataTypeConverter))]` to use a specific conversion provider, or `[DbHasConversion<T, TConverter>]` for a `DataTypeConverter`. A non-empty value that can't be converted throws `CsvFormatException`, naming the line, column and value, while the file loads. With `ReadOnly=true`, inserts, updates and deletes throw `ReadOnlyDataSourceException`.

`SaveNewFile` writes a header row of each property's `[DbColumn]` name (or, for order-only columns, the property name with `Naming.ColumnCasing` applied), so a saved file maps back by name.

### CSV options from configuration

`CsvOptions` are first filled from the settings' `AdditionalProperties` (so they can live in appsettings.json), then your optional action runs. The values are keyed by `CsvOptions` property name (`Separator`, `RowsToSkip`, `TrimData`, `HeaderMode`, ...). `Aliases` are written as `|`-separated groups of `,`-separated names, e.g. `"CategoryName,Category Name|Qty,Quantity"`.

## Part of Gears.Framework

This library is one piece of [Gears.Framework](https://github.com/TernaryTech-io/Gears.Framework), a framework that simplifies working with data from multiple sources (files, databases and APIs) behind one CRUD-style API (`Fetch`, `Insert`, `Update`, `Upsert`, `Delete`, `AsQueryable`) with attribute-driven auto-configuration.

Targets `net10.0`. Early and actively evolving; APIs may change.

## License

See [LICENSE](https://github.com/TernaryTech-io/Gears.Data.Csv/blob/main/LICENSE).
