using System.IO.Abstractions;

namespace Shebrat.Core.Sessions;

public class CoreEngineSession : CorePersistedSessionBase, IEngineSession
{
    public string ProfileName { get; }

    /// <inheritdoc cref="CorePersistedSessionBase(IFileSystem, ProfileDataLocations?, DateTimeOffset)"/>
    public CoreEngineSession(IFileSystem fileSystem, string profileName, ProfileDataLocations? locations, DateTimeOffset createdAt)
        : base(fileSystem, locations, createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileName);
        ProfileName = profileName;
    }
}