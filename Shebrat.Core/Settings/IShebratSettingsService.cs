namespace Shebrat.Core.Settings;

public interface IShebratSettingsService : IReadableSettings
{
    SettingsLayerStack GetSettingsLayerStack();
}