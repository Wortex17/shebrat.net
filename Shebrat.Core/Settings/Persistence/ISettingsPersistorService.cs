using System.Diagnostics.CodeAnalysis;

namespace Shebrat.Core.Settings.Persistence;

/// <summary>
/// Creates the persistors that layers are given on creation
/// </summary>
public interface ISettingsPersistorService
{
    /// <returns>Whether the layer is persisted; layers without a persistor are not</returns>
    bool TryCreatePersistor(string layerName, [NotNullWhen(true)] out ISettingsPersistor? persistor);
}