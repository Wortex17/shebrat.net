namespace Shebrat.Core.Settings;

/// <summary>
/// How the value of a layer combines with the values of the layers below it.
/// </summary>
public enum SettingLayerInstruction
{
    /// <summary>
    /// The value of the layer replaces the values of all lower layers.
    /// </summary>
    Redefine,
}