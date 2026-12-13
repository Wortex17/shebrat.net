using Shebrat.Core.Settings.Persistence;

namespace Shebrat.Core.Settings.Defaults;

public static class DefaultSettingLayerSetup
{
    /// <summary>
    /// Creates the default stack without persistence and without defaults
    /// </summary>
    /// <inheritdoc cref="CreateStack(IReadOnlyList{string}, ISettingsPersistorService?, IDefaultSettingsFactory?, ISettingsRegistry?, out List{string}, out List{string})"/>
    public static SettingsLayerStack CreateStack(IReadOnlyList<string> args, out List<string> argumentErrors)
    {
        return CreateStack(args, null, null, null, out argumentErrors, out _);
    }

    /// <summary>
    /// Creates the default stack without defaults
    /// </summary>
    /// <inheritdoc cref="CreateStack(IReadOnlyList{string}, ISettingsPersistorService?, IDefaultSettingsFactory?, ISettingsRegistry?, out List{string}, out List{string})"/>
    public static SettingsLayerStack CreateStack(IReadOnlyList<string> args, ISettingsPersistorService? persistorService,
        out List<string> argumentErrors, out List<string> persistenceErrors)
    {
        return CreateStack(args, persistorService, null, null, out argumentErrors, out persistenceErrors);
    }

    /// <param name="args">Read into the <see cref="DefaultSettingLayerNames.HostLaunch"/> layer, see <see cref="SettingsCliUtils.ReadValues"/>.
    /// The layer is read-only afterwards.</param>
    /// <param name="persistorService">Gives each layer its persistor, which loads the layer right away. Without it, no layer is persistable.</param>
    /// <param name="defaultSettingsFactory">Sets up the <see cref="DefaultSettingLayerNames.HostDefault"/> layer, which is read-only afterwards</param>
    /// <param name="registry">For the stack to resolve with, see <see cref="SettingsLayerStack.Registry"/></param>
    /// <param name="argumentErrors">One message per skipped command line option</param>
    /// <param name="persistenceErrors">
    /// One message per layer whose stored settings could not be loaded.
    /// Such a layer starts empty and is not persistable, so saving does not overwrite what is stored.
    /// </param>
    /// <returns>The stack, writing to the <see cref="DefaultSettingLayerNames.HostRuntime"/> layer by default</returns>
    public static SettingsLayerStack CreateStack(IReadOnlyList<string> args, ISettingsPersistorService? persistorService,
        IDefaultSettingsFactory? defaultSettingsFactory, ISettingsRegistry? registry, out List<string> argumentErrors, out List<string> persistenceErrors)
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
        defaultSettingsFactory?.SetupDefaultSettings(hostDefaultSettings);
        // The defaults are what the Host's code says, so nothing may change them later
        hostDefaultSettings.IsReadOnly = true;
        var hostPackageSettings = CreateLayer(DefaultSettingLayerNames.HostPackage, true);
        // The package is part of the installation, so it is only read
        hostPackageSettings.IsReadOnly = true;
        var engineSystemSettings = CreateLayer(DefaultSettingLayerNames.EngineSystem);
        var engineUserSettings = CreateLayer(DefaultSettingLayerNames.EngineUser);
        var hostSystemSettings = CreateLayer(DefaultSettingLayerNames.HostSystem);
        var hostUserSettings = CreateLayer(DefaultSettingLayerNames.HostUser);
        var engineProfileSettings = CreateLayer(DefaultSettingLayerNames.EngineProfile);
        var hostProfileSettings = CreateLayer(DefaultSettingLayerNames.HostProfile);
        var hostLaunchSettings = CreateLayer(DefaultSettingLayerNames.HostLaunch, true);
        var hostRuntimeSettings = CreateLayer(DefaultSettingLayerNames.HostRuntime, true);
        persistenceErrors = loadErrors;

        foreach (var (key, rawValue) in SettingsCliUtils.ReadValues(args, out argumentErrors))
            hostLaunchSettings.SetSettingValueRaw(key, rawValue);
        // The launch settings are what the command line said, so nothing may change them later
        hostLaunchSettings.IsReadOnly = true;

        return new SettingsLayerStack([
            hostDefaultSettings,
            hostPackageSettings,
            engineSystemSettings,
            engineUserSettings,
            hostSystemSettings,
            hostUserSettings,
            engineProfileSettings,
            hostProfileSettings,
            hostLaunchSettings,
            hostRuntimeSettings
        ], DefaultSettingLayerNames.HostRuntime, registry);
    }
}