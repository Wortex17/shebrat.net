namespace Shebrat.Core.Settings;

public static class SettingsExtensions
{
    /// <summary>
    /// Gets the value of <paramref name="key"/>, or <paramref name="fallback"/> if there is none.
    /// </summary>
    /// <exception cref="InvalidOperationException">The value cannot be read as <typeparamref name="T"/></exception>
    public static T GetOrDefault<T>(this IReadableSettings settings, string key, T fallback)
    {
        return settings.TryGet<T>(key, out var value) ? value : fallback;
    }
}