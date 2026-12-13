using System.Diagnostics.CodeAnalysis;

namespace Shebrat.Core.Settings.Persistence;

/// <summary>
/// Knows where the settings of each layer are stored
/// </summary>
public interface ISettingsPersistenceLocatorService
{
    /// <returns>Whether the layer is stored in a file; layers without one are not persisted</returns>
    bool TryGetLayerFilePath(string layerName, [NotNullWhen(true)] out string? filePath);
}