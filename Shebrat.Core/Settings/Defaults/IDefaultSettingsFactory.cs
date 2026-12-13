namespace Shebrat.Core.Settings.Defaults;

/// <summary>
/// Sets up the defaults a Host defines in its code, see <see cref="DefaultSettingLayerNames.HostDefault"/>.
/// </summary>
public interface IDefaultSettingsFactory
{
    /// <param name="layer">The <see cref="DefaultSettingLayerNames.HostDefault"/> layer, read-only once the setup is done</param>
    void SetupDefaultSettings(IWritableSettingsLayer layer);
}