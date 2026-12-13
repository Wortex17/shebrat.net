namespace Shebrat.Core.Sessions;

/// <summary>
/// A session of the Profile that every later <see cref="IHostRuntimeSession"/> continues where the last one ended
/// </summary>
public interface IPersistedSession : IShebratSession
{
    /// <summary>
    /// When a <see cref="IHostRuntimeSession"/> last started in this session
    /// </summary>
    public DateTimeOffset? LastStartedAt { get; }

    /// <summary>
    /// Where the Profile keeps the data of this session; without locations, the session only lives in memory
    /// </summary>
    public ProfileDataLocations? Locations { get; }

    /// <summary>
    /// Whether <see cref="SaveAsync"/> stores the session in <see cref="ProfileDataLocations.SessionFilePath"/>
    /// </summary>
    public bool IsPersistable { get; }

    /// <summary>
    /// Continues the session in a <see cref="IHostRuntimeSession"/> that started at <paramref name="startedAt"/>
    /// </summary>
    public void MarkStarted(DateTimeOffset startedAt);

    /// <exception cref="InvalidOperationException">The session is not <see cref="IsPersistable"/></exception>
    public Task SaveAsync(CancellationToken cancellationToken = default);
}