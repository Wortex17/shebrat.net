namespace Shebrat.Core.Settings;

public interface IShebratSettingsService : IWritableSettings
{
    SettingsLayerStack GetSettingsLayerStack();
}