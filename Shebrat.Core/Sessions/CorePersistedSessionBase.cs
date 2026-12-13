using System.IO.Abstractions;
using System.Text.Json;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Stores the state of a session as a JSON object in <see cref="ProfileDataLocations.SessionFilePath"/>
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
            if (TryLoad(locations.SessionFilePath, out var storedState))
            {
                Id = storedState.Id;
                CreatedAt = storedState.CreatedAt;
                _lastStartedAt = storedState.LastStartedAt;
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

    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        if (!IsPersistable || Locations is null)
            throw new InvalidOperationException("The session is not persistable");
        StoredSessionState state;
        lock (_lock)
            state = new StoredSessionState(Id, CreatedAt, _lastStartedAt);
        var json = JsonSerializer.Serialize(state, JsonOptions);

        var filePath = Locations.SessionFilePath;
        var directory = _fileSystem.Path.GetDirectoryName(filePath)!;
        _fileSystem.Directory.CreateDirectory(directory);
        // Writing a temporary file first and then replacing the file with it keeps the session stored before if the save fails
        var tempFilePath = _fileSystem.Path.Combine(directory, $"{_fileSystem.Path.GetFileName(filePath)}.{_fileSystem.Path.GetRandomFileName()}.tmp");
        try
        {
            await _fileSystem.File.WriteAllTextAsync(tempFilePath, json, cancellationToken);
            _fileSystem.File.Move(tempFilePath, filePath, true);
        }
        catch
        {
            TryDeleteFile(tempFilePath);
            throw;
        }
    }

    /// <exception cref="InvalidDataException">The file does not hold a valid session</exception>
    private bool TryLoad(string filePath, out StoredSessionState storedState)
    {
        storedState = null!;
        if (!_fileSystem.File.Exists(filePath))
            return false;

        var json = _fileSystem.File.ReadAllText(filePath);
        try
        {
            storedState = JsonSerializer.Deserialize<StoredSessionState>(json, JsonOptions)
                ?? throw new InvalidDataException($"The session file '{filePath}' holds no session");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The session file '{filePath}' is not valid: {exception.Message}", exception);
        }
        if (storedState.Id == Guid.Empty)
            throw new InvalidDataException($"The session file '{filePath}' has no id");
        return true;
    }

    private void TryDeleteFile(string filePath)
    {
        try
        {
            _fileSystem.File.Delete(filePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The original failure matters more than a temporary file left behind
        }
    }

    private sealed record StoredSessionState(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset? LastStartedAt);

    // The file is read by people too, so it is indented; comments and trailing commas are skipped so hand-edited files still load
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly IFileSystem _fileSystem;
    private readonly Lock _lock = new();
    private DateTimeOffset? _lastStartedAt;
}