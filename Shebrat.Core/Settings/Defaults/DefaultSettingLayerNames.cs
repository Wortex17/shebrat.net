namespace Shebrat.Core.Settings.Defaults;

public static class DefaultSettingLayerNames
{
    /// <summary>
    /// The Host-defined defaults, usually read-only and not persisted.
    /// </summary>
    public const string HostDefault = "HostDefault";
    /// <summary>
    /// The host-independent settings of the host system user, spanning all hosts and runtimes.
    /// Usually preferences shared between hosts go in there.
    /// </summary>
    public const string SystemProfile = "SystemProfile";
    /// <summary>
    /// The global settings of the host system, usually spanning all users, spanning all runtimes.
    /// Typical target for settings stored per host executable, like executable specific debug settings.
    /// </summary>
    public const string HostGlobal = "HostGlobal";
    /// <summary>
    /// The settings of the host user, spanning all runtimes.
    /// Typical target for settings stored per host-user, like UI theme settings.
    /// </summary>
    public const string HostUser = "HostUser";
    /// <summary>
    /// The settings of the host runtime launch, usually read-only and not persisted.
    /// Typical target for CLI and ENV driven overrides
    /// </summary>
    public const string HostLaunch = "HostLaunch";
    /// <summary>
    /// The settings of the host runtime, usually read-only and not persisted.
    /// Typical target for runtime driven overrides
    /// </summary>
    public const string HostRuntime = "HostRuntime";
}