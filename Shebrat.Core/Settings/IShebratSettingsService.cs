namespace Shebrat.Core.Settings;

public interface IShebratSettingsService : IReadableSettings
{
    public SettingsLayerStack GetSettingsLayerStack();
}