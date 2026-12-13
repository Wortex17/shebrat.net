using System.IO.Abstractions;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Stores the state of a session in <see cref="ProfileDataLocations.SessionFilePath"/>, see <see cref="PersistedSessionFile"/>
/// </summary>
public abstract class CorePersistedSessionBase : CoreSessionBase, IPersistedSession
{
    public DateTimeOffset? LastStartedAt
    {
        get
        {
            lock (_lock)
                return _lastStartedAt;
        }
    }

    public ProfileDataLocations? Locations { get; }

    public bool IsPersistable { get; }

    /// <summary>
    /// Why the stored session could not be loaded; the session then starts anew and is not persistable, so it never overwrites the stored one
    /// </summary>
    public string? LoadError { get; }

    /// <param name="createdAt">When the session is created if none is stored yet</param>
    protected CorePersistedSessionBase(IFileSystem fileSystem, ProfileDataLocations? locations, DateTimeOffset createdAt)
        : base(createdAt)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        _fileSystem = fileSystem;
        Locations = locations;
        if (locations is null)
            return;

        try
        {
            if (PersistedSessionFile.TryRead(fileSystem, locations.SessionFilePath, out var info))
            {
                Id = info.Id;
                CreatedAt = info.CreatedAt;
                _lastStartedAt = info.LastStartedAt;
            }
            IsPersistable = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            LoadError = $"The session file '{locations.SessionFilePath}' could not be loaded: {exception.Message}";
        }
    }

    public void MarkStarted(DateTimeOffset startedAt)
    {
        lock (_lock)
            _lastStartedAt = startedAt;
    }

    public Task SaveAsync(CancellationToken cancellationToken = default)
    {
        if (!IsPersistable || Locations is null)
            throw new InvalidOperationException("The session is not persistable");
        PersistedSessionInfo info;
        lock (_lock)
            info = new PersistedSessionInfo(Id, CreatedAt, _lastStartedAt);
        return PersistedSessionFile.WriteAsync(_fileSystem, Locations.SessionFilePath, info, cancellationToken);
    }

    private readonly IFileSystem _fileSystem;
    private readonly Lock _lock = new();
    private DateTimeOffset? _lastStartedAt;
}