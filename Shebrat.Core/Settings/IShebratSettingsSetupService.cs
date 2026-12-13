namespace Shebrat.Core.Settings;

public interface IShebratSettingsSetupService
{
    /// <param name="registry">For the stack to resolve with, see <see cref="SettingsLayerStack.Registry"/></param>
    SettingsLayerStack CreateSettingsLayerStack(ISettingsRegistry? registry);
}