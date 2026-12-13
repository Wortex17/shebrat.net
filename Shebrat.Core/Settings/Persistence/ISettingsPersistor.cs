using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings.Persistence;

/// <summary>
/// Loads and stores the settings of one layer, eg. in a file
/// </summary>
public interface ISettingsPersistor
{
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
    /// <exception cref="IOException">The settings cannot be written</exception>
    /// <exception cref="UnauthorizedAccessException">The settings may not be written</exception>
    Task SaveAsync(IReadOnlyDictionary<string, JsonNode?> settings, CancellationToken cancellationToken = default);
}