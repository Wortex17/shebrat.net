using System.IO.Abstractions;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Shebrat.Core.Settings.Persistence;

/// <summary>
/// Stores the settings of a layer as one JSON object in a file
/// </summary>
public sealed class JsonFileSettingsPersistor : ISettingsPersistor
{
    public string FilePath { get; }

    public string Location => FilePath;

    public bool IsReadOnly
    {
        get
        {
            if (_isReadOnly)
                return true;
            try
            {
                return _fileSystem.File.Exists(FilePath) && _fileSystem.File.GetAttributes(FilePath).HasFlag(FileAttributes.ReadOnly);
            }
            // The file was removed since it was checked, so it can be written again
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            {
                return false;
            }
            // A file whose attributes cannot even be read cannot be written either
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return true;
            }
        }
    }

    /// <param name="isReadOnly">Makes the persistor read-only, whether or not the file is read-only in the file system</param>
    public JsonFileSettingsPersistor(IFileSystem fileSystem, string filePath, bool isReadOnly = false)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _fileSystem = fileSystem;
        FilePath = fileSystem.Path.GetFullPath(filePath);
        _isReadOnly = isReadOnly;
    }

    public IReadOnlyDictionary<string, JsonNode?> Load()
    {
        var settings = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        if (!_fileSystem.File.Exists(FilePath))
            return settings;

        var json = _fileSystem.File.ReadAllText(FilePath);
        try
        {
            if (JsonNode.Parse(json, documentOptions: ReadOptions) is not JsonObject storedSettings)
                throw new InvalidDataException($"The settings file '{FilePath}' does not hold a JSON object");
            foreach (var (key, rawValue) in storedSettings)
            {
                if (string.IsNullOrWhiteSpace(key))
                    throw new InvalidDataException($"The settings file '{FilePath}' has a blank key");
                settings[key] = rawValue?.DeepClone();
            }
        }
        // JsonObject reports duplicate keys with an ArgumentException
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            throw new InvalidDataException($"The settings file '{FilePath}' is not valid: {exception.Message}", exception);
        }
        return settings;
    }

    public async Task SaveAsync(IReadOnlyDictionary<string, JsonNode?> settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (_isReadOnly)
            throw new InvalidOperationException($"The settings file '{FilePath}' is read-only");
        // Without settings nothing is written, so layers that are never set leave no empty files behind
        if (settings.Count == 0)
            return;

        // Keys are sorted so the file changes as little as possible between saves
        var storedSettings = new JsonObject();
        foreach (var (key, rawValue) in settings.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            storedSettings[key] = rawValue?.DeepClone();
        var json = storedSettings.ToJsonString(WriteOptions);

        var directory = _fileSystem.Path.GetDirectoryName(FilePath)!;
        _fileSystem.Directory.CreateDirectory(directory);
        // Writing a temporary file first and then replacing the file with it keeps the settings stored before if the save fails
        var tempFilePath = _fileSystem.Path.Combine(directory, $"{_fileSystem.Path.GetFileName(FilePath)}.{_fileSystem.Path.GetRandomFileName()}.tmp");
        try
        {
            await _fileSystem.File.WriteAllTextAsync(tempFilePath, json, cancellationToken);
            _fileSystem.File.Move(tempFilePath, FilePath, true);
        }
        catch
        {
            TryDeleteFile(tempFilePath);
            throw;
        }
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

    // Comments and trailing commas are skipped so hand-edited files still load; saving does not keep them
    private static readonly JsonDocumentOptions ReadOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    // The file is read by people too, so it is indented and does not escape < > & and non-ASCII letters
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly IFileSystem _fileSystem;
    private readonly bool _isReadOnly;
}