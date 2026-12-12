namespace Shebrat.Core.Settings.Defaults;

public static class DefaultSettingLayerSetup
{
    /// <param name="args">Read into the <see cref="DefaultSettingLayerNames.HostRuntime"/> layer, see <see cref="SettingsCliUtils.ReadValues"/></param>
    /// <param name="argumentErrors">One message per skipped command line option</param>
    public static SettingsLayerStack CreateStack(IReadOnlyList<string> args, bool includeSystem, out List<string> argumentErrors)
    {
        var hostDefaultSettings = new SettingsLayerStore(DefaultSettingLayerNames.HostDefault);
        var systemProfileSettings = new SettingsLayerStore(DefaultSettingLayerNames.SystemProfile);
        var hostGlobalSettings = new SettingsLayerStore(DefaultSettingLayerNames.HostGlobal);
        var hostUserSettings = new SettingsLayerStore(DefaultSettingLayerNames.HostUser);
        var hostRuntimeSettings = new SettingsLayerStore(DefaultSettingLayerNames.HostRuntime);

        foreach (var (key, rawValue) in SettingsCliUtils.ReadValues(args, out argumentErrors))
            hostRuntimeSettings.SetSettingValueRaw(key, rawValue);

        return new SettingsLayerStack([
            hostDefaultSettings,
            systemProfileSettings,
            hostGlobalSettings,
            hostUserSettings,
            hostRuntimeSettings
        ]);
    }
}