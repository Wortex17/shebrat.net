using System.IO.Abstractions;

namespace Shebrat.Core.Sessions;

public class CoreHostSession : CorePersistedSessionBase, IHostSession
{
    public IEngineSession EngineSession { get; }

    /// <inheritdoc cref="CorePersistedSessionBase(IFileSystem, ProfileDataLocations?, DateTimeOffset)"/>
    public CoreHostSession(IFileSystem fileSystem, IEngineSession engineSession, ProfileDataLocations? locations, DateTimeOffset createdAt)
        : base(fileSystem, locations, createdAt)
    {
        ArgumentNullException.ThrowIfNull(engineSession);
        EngineSession = engineSession;
    }
}