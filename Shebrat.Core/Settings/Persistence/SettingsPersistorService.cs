using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;

namespace Shebrat.Core.Settings.Persistence;

/// <summary>
/// Persists each layer in the JSON file that <see cref="ISettingsPersistenceLocatorService"/> names for it
/// </summary>
public class SettingsPersistorService(IFileSystem fileSystem, ISettingsPersistenceLocatorService locator) : ISettingsPersistorService
{
    public bool TryCreatePersistor(string layerName, [NotNullWhen(true)] out ISettingsPersistor? persistor)
    {
        if (!locator.TryGetLayerFilePath(layerName, out var filePath))
        {
            persistor = null;
            return false;
        }
        persistor = new JsonFileSettingsPersistor(fileSystem, filePath);
        return true;
    }
}