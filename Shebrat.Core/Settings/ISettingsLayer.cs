namespace Shebrat.Core.Settings;

/// <summary>
/// One layer of settings, eg. <c>Default</c> or <c>HostOverrides</c>.
/// </summary>
public interface ISettingsLayer
{
    /// <summary>
    /// The name of the layer, unique within a stack. Compared ordinally.
    /// </summary>
    string LayerName { get; }
}