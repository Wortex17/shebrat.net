namespace Shebrat.Core.Settings;

public interface IReadableSettingsLayerStack : IReadableSettings
{
    /// <summary>
    /// The layers used for resolving &amp; reading, by priority, lowest priority first
    /// </summary>
    public IReadOnlyList<IReadableSettingsLayer> ReadableLayers { get; }

    /// <summary>
    /// Declares the settings that exist, set or not. Resolving tells whether a setting is declared.
    /// </summary>
    ISettingsRegistry? Registry { get; }

    /// <summary>
    /// Finds the keys of all settings that are set in any layer, with the layers that set them.
    /// </summary>
    /// <returns>The layers by key, lowest priority first, so the last one decides. Keys compared ordinally, a snapshot.</returns>
    Dictionary<string, List<IReadableSettingsLayer>> FindReadableSettingsKeyLayers();
}