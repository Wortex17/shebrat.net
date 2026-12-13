using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings.Persistence;

/// <summary>
/// Loads and stores the settings of one layer, eg. in a file
/// </summary>
public interface ISettingsPersistor
{
    /// <summary>
    /// Whether the stored settings can only be loaded, not saved, eg. a file that is read-only in the file system.
    /// Evaluated on each call, so it follows changes of the storage.
    /// </summary>
    bool IsReadOnly { get; }

    /// <summary>
    /// Where the settings are stored, for people to read, eg. a file path
    /// </summary>
    string Location { get; }

    /// <summary>
    /// Loads the stored settings. Nothing stored yet loads as no settings.
    /// </summary>
    /// <returns>Valid keys only, with values not shared with anything else</returns>
    /// <exception cref="IOException">The stored settings cannot be read</exception>
    /// <exception cref="UnauthorizedAccessException">The stored settings may not be read</exception>
    /// <exception cref="InvalidDataException">The stored settings are malformed</exception>
    IReadOnlyDictionary<string, JsonNode?> Load();

    /// <summary>
    /// Stores <paramref name="settings"/>, replacing everything stored before.
    /// Empty settings are not stored, and what was stored before is kept.
    /// </summary>
    /// <exception cref="InvalidOperationException">The persistor was made read-only, see <see cref="IsReadOnly"/></exception>
    /// <exception cref="IOException">The settings cannot be written</exception>
    /// <exception cref="UnauthorizedAccessException">The settings may not be written</exception>
    Task SaveAsync(IReadOnlyDictionary<string, JsonNode?> settings, CancellationToken cancellationToken = default);
}