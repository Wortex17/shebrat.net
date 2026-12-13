namespace Shebrat.Core.Settings;

public interface IPersistableSettings : IWritableSettings
{
    /// <summary>
    /// Whether <see cref="SaveAsync"/> can store the settings
    /// </summary>
    bool IsPersistable { get; }

    /// <summary>
    /// Stores the settings, so they are loaded again on the next start.
    /// </summary>
    /// <remarks>See <see cref="SettingsExtensions.SaveIfPersistableAsync"/> to save only settings that are persistable</remarks>
    /// <exception cref="InvalidOperationException">The settings are not persistable, see <see cref="IsPersistable"/></exception>
    /// <exception cref="IOException">The settings cannot be stored</exception>
    /// <exception cref="UnauthorizedAccessException">The settings may not be stored</exception>
    Task SaveAsync(CancellationToken cancellationToken = default);
}