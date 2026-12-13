namespace Shebrat.Core.Sessions;

/// <summary>
/// What the file of a persisted session stores: the data that identifies the session
/// </summary>
/// <param name="LastStartedAt">See <see cref="IPersistedSession.LastStartedAt"/></param>
public sealed record PersistedSessionInfo(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset? LastStartedAt);