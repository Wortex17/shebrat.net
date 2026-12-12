namespace Shebrat.Core.Settings.Defaults;

public static class DefaultSettingLayerSetup
{
    public static SettingsLayerStack CreateStack(string[] args, bool includeSystem = true)
    {
        var hostDefaultSettings = new SettingsLayerStore(DefaultSettingLayerNames.HostDefault);
        var systemProfileSettings = new SettingsLayerStore(DefaultSettingLayerNames.SystemProfile);
        var hostGlobalSettings = new SettingsLayerStore(DefaultSettingLayerNames.HostGlobal);
        var hostUserSettings = new SettingsLayerStore(DefaultSettingLayerNames.HostUser);
        var hostRuntimeSettings = new SettingsLayerStore(DefaultSettingLayerNames.HostRuntime);

        return new SettingsLayerStack([
            hostDefaultSettings,
            systemProfileSettings,
            hostGlobalSettings,
            hostUserSettings,
            hostRuntimeSettings
        ]);
    }
}