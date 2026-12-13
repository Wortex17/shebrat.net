namespace Shebrat.Core.Settings;

/// <summary>
/// Creates the <see cref="ISettingsRegistry"/> of the <see cref="IShebratSettingsService"/>
/// </summary>
public interface IShebratSettingsRegistryFactoryService
{
    ISettingsRegistry CreateRegistry();
}