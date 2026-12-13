namespace Shebrat.Core.Settings.Defaults;

/// <summary>
/// The layers of the default stack, lowest priority first, see <c>docs/ApplicationStructure.md</c>.
/// <c>Engine…</c> layers apply to all Hosts of the Engine, <c>Host…</c> layers to the running Host only.
/// </summary>
public static class DefaultSettingLayerNames
{
    /// <summary>
    /// The defaults the Host defines in its code. Not persisted.
    /// </summary>
    public const string HostDefault = "HostDefault";
    /// <summary>
    /// The sidecar settings file packaged with the Host executable. Loaded, but read-only and never saved.
    /// </summary>
    public const string HostPackage = "HostPackage";
    /// <summary>
    /// The machine-wide settings for all Hosts of the Engine.
    /// </summary>
    public const string EngineSystem = "EngineSystem";
    /// <summary>
    /// The HostUser's settings for all Hosts of the Engine; the defaults of all their Profiles.
    /// </summary>
    public const string EngineUser = "EngineUser";
    /// <summary>
    /// The machine-wide settings for this Host.
    /// </summary>
    public const string HostSystem = "HostSystem";
    /// <summary>
    /// The HostUser's settings for this Host; the defaults of all their Profiles for this Host.
    /// </summary>
    public const string HostUser = "HostUser";
    /// <summary>
    /// The Profile's settings for all Hosts of the Engine. Overrides all settings of the system and the HostUser.
    /// </summary>
    public const string EngineProfile = "EngineProfile";
    /// <summary>
    /// The Profile's settings for this Host.
    /// </summary>
    public const string HostProfile = "HostProfile";
    /// <summary>
    /// The settings given at launch, eg. by command line arguments. Read-only once filled, not persisted.
    /// </summary>
    public const string HostLaunch = "HostLaunch";
    /// <summary>
    /// The settings changed while the Host runs; lives as long as the HostRuntimeSession. Not persisted.
    /// </summary>
    public const string HostRuntime = "HostRuntime";
}