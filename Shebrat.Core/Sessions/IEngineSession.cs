namespace Shebrat.Core.Sessions;

/// <summary>
/// The session of a Profile, shared by all Hosts of the Engine.
/// It is created on the first launch of any Host in the Profile.
/// </summary>
public interface IEngineSession : IPersistedSession
{
    public string ProfileName { get; }
}