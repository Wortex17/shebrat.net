namespace Shebrat.Core.Sessions;

public abstract class CoreSessionBase : IShebratSession
{
    public Guid Id { get; protected init; }

    public DateTimeOffset CreatedAt { get; protected init; }

    /// <summary>
    /// Creates a new session with a new <see cref="Id"/>
    /// </summary>
    protected CoreSessionBase(DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        CreatedAt = createdAt;
    }
}