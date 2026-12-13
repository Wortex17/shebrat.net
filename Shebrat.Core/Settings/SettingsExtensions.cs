namespace Shebrat.Core.Settings;

public static class SettingsExtensions
{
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