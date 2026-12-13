namespace Shebrat.Core.Settings;

public static class SettingsExtensions
{
    /// <summary>
    /// Declares the setting <paramref name="key"/>
    /// </summary>
    /// <inheritdoc cref="ISettingsRegistry.Declare"/>
    public static SettingDeclaration Declare(this ISettingsRegistry registry, string key, string? description = null)
    {
        var declaration = new SettingDeclaration(key, description);
        registry.Declare(declaration);
        return declaration;
    }

    /// <summary>
    /// Declares the setting <paramref name="key"/> unless it is declared already, eg. by another module
    /// </summary>
    /// <returns>Whether the setting was declared now</returns>
    /// <exception cref="ArgumentException">The key is invalid</exception>
    public static bool TryDeclare(this ISettingsRegistry registry, string key, string? description = null)
    {
        if (registry.IsDeclared(key))
            return false;
        // Another thread may still declare the key in between, then this throws like Declare
        registry.Declare(key, description);
        return true;
    }

    /// <summary>
    /// Gets the value of <paramref name="key"/>, or <paramref name="fallback"/> if there is none.
    /// </summary>
    /// <exception cref="InvalidOperationException">The value cannot be read as <typeparamref name="T"/></exception>
    public static T GetOrDefaultSettingValue<T>(this IReadableSettings settings, string key, T fallback)
    {
        return settings.TryGetSettingValue<T>(key, out var value) ? value : fallback;
    }

    /// <summary>
    /// Saves <paramref name="settings"/> if they are persistable, see <see cref="IPersistableSettings.IsPersistable"/>
    /// </summary>
    /// <returns>Whether they were saved</returns>
    /// <exception cref="IOException">The settings cannot be stored</exception>
    /// <exception cref="UnauthorizedAccessException">The settings may not be stored</exception>
    public static async Task<bool> SaveIfPersistableAsync(this IPersistableSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.IsPersistable)
            return false;
        await settings.SaveAsync(cancellationToken);
        return true;
    }
}