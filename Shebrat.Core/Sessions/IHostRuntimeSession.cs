namespace Shebrat.Core.Sessions;

/// <summary>
/// Represents a singular ongoing runtime for one launch of the host.
/// </summary>
public interface IHostRuntimeSession
{
    public Guid Id { get; }
}