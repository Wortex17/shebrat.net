namespace Shebrat.Core.Settings;

/// <summary>
/// States that a setting exists, whether any layer sets it or not, see <see cref="ISettingsRegistry"/>.
/// </summary>
public sealed class SettingDeclaration
{
    public string Key { get; }

    /// <summary>
    /// What the setting is for, eg. to show to users listing the settings
    /// </summary>
    public string? Description { get; }

    /// <exception cref="ArgumentException">The key is invalid</exception>
    public SettingDeclaration(string key, string? description = null)
    {
        SettingsUtil.ValidateKey(key);
        Key = key;
        Description = description;
    }
}