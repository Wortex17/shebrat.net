namespace Shebrat.Core.Sessions;

/// <summary>
/// The session of a Host in a Profile.
/// It is created on the first launch of the Host in the Profile.
/// </summary>
public interface IHostSession : IPersistedSession
{
    /// <summary>
    /// The session of the same Profile for all Hosts of the Engine
    /// </summary>
    public IEngineSession EngineSession { get; }
}