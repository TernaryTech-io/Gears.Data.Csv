using Csv;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Gears.Data.Csv;

/// <summary>
/// Registration and configuration helpers for the CSV provider. The registration overloads
/// differ only in where the settings come from (configured in code, an instance, or configuration).
/// </summary>
/// <remarks>
/// The <see cref="CsvOptions"/> are first populated from the settings'
/// <see cref="DataSourceSettings.AdditionalProperties"/> (see <see cref="ApplyCsvOptionsFromProperties"/>);
/// the optional provider action runs afterwards to add to or override them.
/// </remarks>
public static class CsvLineExtensions
{
    #region Configured in code
    /// <summary>Registers a CSV data source for <typeparamref name="TInterface"/>, configuring its settings in code.</summary>
    /// <typeparam name="TInterface">The record interface served by the data source.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="configureSettings">Configures the data source's settings.</param>
    /// <param name="configureProvider">Optionally adds to or overrides the <see cref="CsvOptions"/> used to read the file.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <exception cref="TernaryDataSettingsException">The settings have validation errors.</exception>
    public static IServiceCollection UseCsvDataSource<TInterface>(this IServiceCollection services,
        Action<DatabaseSettings> configureSettings, Action<DatabaseSettings, CsvOptions>? configureProvider = null)
        where TInterface : class, IRecord
        => services.UseCsvDataSource(typeof(TInterface), DependenctInjectionExtentions.CreateSettings(configureSettings), configureProvider);

    /// <inheritdoc cref="UseCsvDataSource{TInterface}(IServiceCollection, Action{DatabaseSettings}, Action{DatabaseSettings, CsvOptions}?)"/>
    public static IServiceCollection UseCsvDataSource<TInterface>(this IServiceCollection services,
        Action<DatabaseSettings> configureSettings, Action<CsvOptions> configureOptions)
        where TInterface : class, IRecord
        => services.UseCsvDataSource<TInterface>(configureSettings, DependenctInjectionExtentions.Adapt(configureOptions));

    /// <inheritdoc cref="UseCsvDataSource{TInterface}(IServiceCollection, Action{DatabaseSettings}, Action{DatabaseSettings, CsvOptions}?)"/>
    public static IServiceCollection UseCsvDataSource(this IServiceCollection services, Type interfaceType,
        Action<DatabaseSettings> configureSettings, Action<DatabaseSettings, CsvOptions>? configureProvider = null)
        => services.UseCsvDataSource(interfaceType, DependenctInjectionExtentions.CreateSettings(configureSettings), configureProvider);
    #endregion
    #region Settings instance
    /// <summary>Registers a CSV data source for <typeparamref name="TInterface"/> using existing settings.</summary>
    /// <typeparam name="TInterface">The record interface served by the data source.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="settings">The data source's settings.</param>
    /// <param name="configureProvider">Optionally adds to or overrides the <see cref="CsvOptions"/> used to read the file.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <exception cref="TernaryDataSettingsException">The settings have validation errors.</exception>
    public static IServiceCollection UseCsvDataSource<TInterface>(this IServiceCollection services,
        DatabaseSettings settings, Action<DatabaseSettings, CsvOptions>? configureProvider = null)
        where TInterface : class, IRecord
        => services.UseCsvDataSource(typeof(TInterface), settings, configureProvider);

    /// <inheritdoc cref="UseCsvDataSource{TInterface}(IServiceCollection, DatabaseSettings, Action{DatabaseSettings, CsvOptions}?)"/>
    public static IServiceCollection UseCsvDataSource<TInterface>(this IServiceCollection services,
        DatabaseSettings settings, Action<CsvOptions> configureOptions)
        where TInterface : class, IRecord
        => services.UseCsvDataSource(typeof(TInterface), settings, DependenctInjectionExtentions.Adapt(configureOptions));

    /// <inheritdoc cref="UseCsvDataSource{TInterface}(IServiceCollection, DatabaseSettings, Action{DatabaseSettings, CsvOptions}?)"/>
    public static IServiceCollection UseCsvDataSource(this IServiceCollection services, Type interfaceType,
        DatabaseSettings settings, Action<DatabaseSettings, CsvOptions>? configureProvider = null)
        => services.AddDataSource<CsvDataSourceOptions, CsvOptions>(
            interfaceType, DataSourceProvider.Csv, settings, ApplyDefaults, configureProvider);
    #endregion
    #region Configuration
    /// <summary>
    /// Registers a CSV data source for <typeparamref name="TInterface"/> using the settings
    /// named <paramref name="name"/> in the <c>TernaryData:DataSources</c> configuration section.
    /// </summary>
    /// <typeparam name="TInterface">The record interface served by the data source.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The configuration root (or the <c>TernaryData</c> section).</param>
    /// <param name="name">The data source's name under <c>DataSources</c>.</param>
    /// <param name="configureProvider">Optionally adds to or overrides the <see cref="CsvOptions"/> used to read the file.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <exception cref="KeyNotFoundException">No data source has that name.</exception>
    /// <exception cref="TernaryDataSettingsException">The settings have validation errors.</exception>
    public static IServiceCollection UseCsvDataSource<TInterface>(this IServiceCollection services,
        IConfiguration configuration, string name, Action<DatabaseSettings, CsvOptions>? configureProvider = null)
        where TInterface : class, IRecord
        => services.UseCsvDataSource(typeof(TInterface), DependenctInjectionExtentions.ReadSettings(configuration, name), configureProvider);

    /// <inheritdoc cref="UseCsvDataSource{TInterface}(IServiceCollection, IConfiguration, string, Action{DatabaseSettings, CsvOptions}?)"/>
    public static IServiceCollection UseCsvDataSource<TInterface>(this IServiceCollection services,
        IConfiguration configuration, string name, Action<CsvOptions> configureOptions)
        where TInterface : class, IRecord
        => services.UseCsvDataSource<TInterface>(configuration, name, DependenctInjectionExtentions.Adapt(configureOptions));

    /// <inheritdoc cref="UseCsvDataSource{TInterface}(IServiceCollection, IConfiguration, string, Action{DatabaseSettings, CsvOptions}?)"/>
    public static IServiceCollection UseCsvDataSource(this IServiceCollection services, Type interfaceType,
        IConfiguration configuration, string name, Action<DatabaseSettings, CsvOptions>? configureProvider = null)
        => services.UseCsvDataSource(interfaceType, DependenctInjectionExtentions.ReadSettings(configuration, name), configureProvider);
    #endregion

    /// <summary>
    /// Applies the settings to the <see cref="CsvOptions"/>: values from
    /// <see cref="DataSourceSettings.AdditionalProperties"/> (see <see cref="ApplyCsvOptionsFromProperties"/>).
    /// </summary>
    public static void ApplyDefaults(DatabaseSettings settings, CsvOptions options)
        => settings.ApplyCsvOptionsFromProperties(options);

    /// <summary>
    /// Builds <see cref="CsvOptions"/> from the settings' <see cref="DataSourceSettings.AdditionalProperties"/>.
    /// </summary>
    /// <param name="_this">The settings to read.</param>
    /// <returns>The CSV options.</returns>
    public static CsvOptions GetCsvOptionsFromProperties(this DataSourceSettings _this)
        => _this.ApplyCsvOptionsFromProperties(new CsvOptions());

    /// <summary>
    /// Sets <paramref name="csvOptions"/> from the settings' <see cref="DataSourceSettings.AdditionalProperties"/>,
    /// keyed by <see cref="CsvOptions"/> property name. Missing or unparseable values keep their defaults.
    /// <c>Aliases</c> are encoded as <c>|</c>-separated groups of <c>,</c>-separated names.
    /// </summary>
    /// <param name="_this">The settings to read.</param>
    /// <param name="csvOptions">The options to update.</param>
    /// <returns><paramref name="csvOptions"/>, for chaining.</returns>
    public static CsvOptions ApplyCsvOptionsFromProperties(this DataSourceSettings _this, CsvOptions csvOptions)
    {
        var props = _this.AdditionalProperties;
        if (props is null || props.Count == 0)
            return csvOptions;

        if (props.TryGetValue(nameof(CsvOptions.RowsToSkip), out var rowsToSkipValue)
            && int.TryParse(rowsToSkipValue, out int rowsToSkip))
                csvOptions.RowsToSkip = rowsToSkip;

        // '\0' (the default) auto-detects the separator from the header row.
        if (props.TryGetValue(nameof(CsvOptions.Separator), out var separatorValue)
            && separatorValue?.Length == 1)
                csvOptions.Separator = separatorValue[0];

        if (props.TryGetValue(nameof(CsvOptions.TrimData), out var trimDataValue)
            && bool.TryParse(trimDataValue, out bool trimData))
                csvOptions.TrimData = trimData;

        // Accepts any System.StringComparison name, e.g. "OrdinalIgnoreCase".
        if (props.TryGetValue(nameof(CsvOptions.Comparer), out var comparerValue)
            && Enum.TryParse(comparerValue, true, out StringComparison comparison)
            && Enum.IsDefined(comparison))
                csvOptions.Comparer = StringComparer.FromComparison(comparison);

        if (props.TryGetValue(nameof(CsvOptions.HeaderMode), out var headerModeValue)
            && Enum.TryParse(headerModeValue, true, out HeaderMode headerMode)
            && Enum.IsDefined(headerMode))
                csvOptions.HeaderMode = headerMode;

        if (props.TryGetValue(nameof(CsvOptions.ValidateColumnCount), out var validateColumnCountValue)
            && bool.TryParse(validateColumnCountValue, out bool validateColumnCount))
                csvOptions.ValidateColumnCount = validateColumnCount;

        if (props.TryGetValue(nameof(CsvOptions.ReturnEmptyForMissingColumn), out var returnEmptyValue)
            && bool.TryParse(returnEmptyValue, out bool returnEmpty))
                csvOptions.ReturnEmptyForMissingColumn = returnEmpty;

        // AdditionalProperties is a flat string dictionary, so alias groups are encoded as
        // "|"-separated groups of ","-separated names, e.g. "CategoryName,Category Name|Qty,Quantity".
        if (props.TryGetValue(nameof(CsvOptions.Aliases), out var aliasesValue)
            && !string.IsNullOrWhiteSpace(aliasesValue))
        {
            var aliases = aliasesValue
                .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(group => group.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Where(group => group.Length > 0)
                .ToList();
            if (aliases.Count > 0)
                csvOptions.Aliases = aliases;
        }

        if (props.TryGetValue(nameof(CsvOptions.AllowNewLineInEnclosedFieldValues), out var allowNewLineValue)
            && bool.TryParse(allowNewLineValue, out bool allowNewLine))
                csvOptions.AllowNewLineInEnclosedFieldValues = allowNewLine;

        if (props.TryGetValue(nameof(CsvOptions.AllowBackSlashToEscapeQuote), out var allowBackSlashValue)
            && bool.TryParse(allowBackSlashValue, out bool allowBackSlash))
                csvOptions.AllowBackSlashToEscapeQuote = allowBackSlash;

        if (props.TryGetValue(nameof(CsvOptions.AllowSingleQuoteToEncloseFieldValues), out var allowSingleQuoteValue)
            && bool.TryParse(allowSingleQuoteValue, out bool allowSingleQuote))
                csvOptions.AllowSingleQuoteToEncloseFieldValues = allowSingleQuote;

        if (props.TryGetValue(nameof(CsvOptions.AllowEnclosedFieldValues), out var allowEnclosedValue)
            && bool.TryParse(allowEnclosedValue, out bool allowEnclosed))
                csvOptions.AllowEnclosedFieldValues = allowEnclosed;

        if (props.TryGetValue(nameof(CsvOptions.AutoRenameHeaders), out var autoRenameValue)
            && bool.TryParse(autoRenameValue, out bool autoRename))
                csvOptions.AutoRenameHeaders = autoRename;

        if (props.TryGetValue(nameof(CsvOptions.NewLine), out var newLineValue)
            && !string.IsNullOrEmpty(newLineValue))
                csvOptions.NewLine = newLineValue;

        return csvOptions;
    }
}

