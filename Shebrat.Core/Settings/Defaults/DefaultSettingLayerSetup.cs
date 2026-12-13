using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Settings.Defaults;

public static class DefaultSettingLayerSetup
{
    /// <summary>
    /// Creates the default stack without persistence
    /// </summary>
    /// <inheritdoc cref="CreateStack(IReadOnlyList{string}, ISettingsPersistorService?, out List{string}, out List{string})"/>
    public static SettingsLayerStack CreateStack(IReadOnlyList<string> args, out List<string> argumentErrors)
    {
        return CreateStack(args, null, out argumentErrors, out _);
    }

    /// <param name="args">Read into the <see cref="DefaultSettingLayerNames.HostLaunch"/> layer, see <see cref="SettingsCliUtils.ReadValues"/>.
    /// The layer is read-only afterwards.</param>
    /// <param name="persistorService">Gives each layer its persistor, which loads the layer right away. Without it, no layer is persistable.</param>
    /// <param name="argumentErrors">One message per skipped command line option</param>
    /// <param name="persistenceErrors">
    /// One message per layer whose stored settings could not be loaded.
    /// Such a layer starts empty and is not persistable, so saving does not overwrite what is stored.
    /// </param>
    /// <returns>The stack, writing to the <see cref="DefaultSettingLayerNames.HostRuntime"/> layer by default</returns>
    public static SettingsLayerStack CreateStack(IReadOnlyList<string> args, ISettingsPersistorService? persistorService,
        out List<string> argumentErrors, out List<string> persistenceErrors)
    {
        List<string> loadErrors = [];
        SettingsLayerStore CreateLayer(string layerName, bool memoryOnly = false)
        {
            if (persistorService is null || !persistorService.TryCreatePersistor(layerName, out var persistor))
                return new SettingsLayerStore(layerName)
                {
                    IsMemoryOnly = memoryOnly
                };
            try
            {
                return new SettingsLayerStore(layerName, persistor)
                {
                    IsMemoryOnly = memoryOnly
                };
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                loadErrors.Add($"{layerName}: {exception.Message}");
                return new SettingsLayerStore(layerName)
                {
                    IsMemoryOnly = memoryOnly
                };
            }
        }

        var hostDefaultSettings = CreateLayer(DefaultSettingLayerNames.HostDefault, true);
        var systemProfileSettings = CreateLayer(DefaultSettingLayerNames.SystemProfile, true);
        var hostGlobalSettings = CreateLayer(DefaultSettingLayerNames.HostGlobal);
        var hostUserSettings = CreateLayer(DefaultSettingLayerNames.HostUser);
        var hostLaunchSettings = CreateLayer(DefaultSettingLayerNames.HostLaunch, true);
        var hostRuntimeSettings = CreateLayer(DefaultSettingLayerNames.HostRuntime, true);
        persistenceErrors = loadErrors;

        foreach (var (key, rawValue) in SettingsCliUtils.ReadValues(args, out argumentErrors))
            hostLaunchSettings.SetSettingValueRaw(key, rawValue);
        // The launch settings are what the command line said, so nothing may change them later
        hostLaunchSettings.IsReadOnly = true;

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