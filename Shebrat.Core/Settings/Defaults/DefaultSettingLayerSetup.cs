namespace Shebrat.Core.Settings.Defaults;

public static class DefaultSettingLayerSetup
{
    /// <param name="args">Read into the <see cref="DefaultSettingLayerNames.HostLaunch"/> layer, see <see cref="SettingsCliUtils.ReadValues"/></param>
    /// <param name="argumentErrors">One message per skipped command line option</param>
    /// <returns>The stack, writing to the <see cref="DefaultSettingLayerNames.HostRuntime"/> layer by default</returns>
    public static SettingsLayerStack CreateStack(IReadOnlyList<string> args, out List<string> argumentErrors)
    {
        var hostDefaultSettings = new SettingsLayerStore(DefaultSettingLayerNames.HostDefault);
        var systemProfileSettings = new SettingsLayerStore(DefaultSettingLayerNames.SystemProfile);
        var hostGlobalSettings = new SettingsLayerStore(DefaultSettingLayerNames.HostGlobal);
        var hostUserSettings = new SettingsLayerStore(DefaultSettingLayerNames.HostUser);
        var hostLaunchSettings = new SettingsLayerStore(DefaultSettingLayerNames.HostLaunch);
        var hostRuntimeSettings = new SettingsLayerStore(DefaultSettingLayerNames.HostRuntime);

        foreach (var (key, rawValue) in SettingsCliUtils.ReadValues(args, out argumentErrors))
            hostLaunchSettings.SetSettingValueRaw(key, rawValue);

        return new SettingsLayerStack([
            hostDefaultSettings,
            systemProfileSettings,
            hostGlobalSettings,
            hostUserSettings,
            hostLaunchSettings,
            hostRuntimeSettings
        ], DefaultSettingLayerNames.HostRuntime);
    }
}