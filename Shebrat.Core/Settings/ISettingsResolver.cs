namespace Shebrat.Core.Settings;

/// <summary>
/// Resolves settings through layers, including a trace of the layers that define them.
/// </summary>
public interface ISettingsResolver
{
    /// <summary>
    /// Resolves the value of <paramref name="key"/> once. Later changes to the layers do not affect the result.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="key"/> is empty or whitespace</exception>
    IResolvedSetting Resolve(string key);
}