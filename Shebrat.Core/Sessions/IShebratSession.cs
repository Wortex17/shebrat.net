namespace Shebrat.Core.Sessions;

/// <summary>
/// A session of the Host or of its Profile, see <c>docs/ApplicationStructure.md</c>
/// </summary>
public interface IShebratSession
{
    public Guid Id { get; }

    /// <summary>
    /// When the session was created; a persisted session keeps the time of its first launch
    /// </summary>
    public DateTimeOffset CreatedAt { get; }
}