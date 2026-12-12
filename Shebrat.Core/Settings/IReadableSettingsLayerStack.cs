namespace Shebrat.Core.Settings;

public interface IReadableSettingsLayerStack : IReadableSettings
{
    /// <summary>
    /// The layers used for resolving & reading, by priority, lowest priority first
    /// </summary>
    public IReadOnlyList<IReadableSettingsLayer> ReadableLayers { get; }
}