namespace Shebrat.Core.Sessions;

/// <summary>
/// Represents a singular ongoing runtime for one launch of the host.
/// It only lives in memory, and continues the sessions of its Profile, which it locks until it is disposed.
/// </summary>
public interface IHostRuntimeSession : IShebratSession, IDisposable
{
    /// <summary>
    /// The session of the Profile for all Hosts of the Engine
    /// </summary>
    public IEngineSession EngineSession { get; }

    /// <summary>
    /// The session of the Profile for this Host
    /// </summary>
    public IHostSession HostSession { get; }
}