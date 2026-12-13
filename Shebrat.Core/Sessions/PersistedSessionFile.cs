using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;
using System.Text.Json;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Reads and writes the file of a persisted session, see <see cref="ProfileDataLocations.SessionFilePath"/>
/// </summary>
public static class PersistedSessionFile
{
    /// <returns><c>false</c> if there is no session file</returns>
    /// <exception cref="InvalidDataException">The file does not hold a valid session</exception>
    public static bool TryRead(IFileSystem fileSystem, string filePath, [NotNullWhen(true)] out PersistedSessionInfo? info)
    {
        info = null;
        if (!fileSystem.File.Exists(filePath))
            return false;

        var json = fileSystem.File.ReadAllText(filePath);
        try
        {
            info = JsonSerializer.Deserialize<PersistedSessionInfo>(json, JsonOptions)
                ?? throw new InvalidDataException($"The session file '{filePath}' holds no session");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The session file '{filePath}' is not valid: {exception.Message}", exception);
        }
        if (info.Id == Guid.Empty)
            throw new InvalidDataException($"The session file '{filePath}' has no id");
        return true;
    }

    public static async Task WriteAsync(IFileSystem fileSystem, string filePath, PersistedSessionInfo info, CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.Serialize(info, JsonOptions);
        var directory = fileSystem.Path.GetDirectoryName(filePath)!;
        fileSystem.Directory.CreateDirectory(directory);
        // Writing a temporary file first and then replacing the file with it keeps the session stored before if the save fails
        var tempFilePath = fileSystem.Path.Combine(directory, $"{fileSystem.Path.GetFileName(filePath)}.{fileSystem.Path.GetRandomFileName()}.tmp");
        try
        {
            await fileSystem.File.WriteAllTextAsync(tempFilePath, json, cancellationToken);
            fileSystem.File.Move(tempFilePath, filePath, true);
        }
        catch
        {
            TryDeleteFile(fileSystem, tempFilePath);
            throw;
        }
    }

    private static void TryDeleteFile(IFileSystem fileSystem, string filePath)
    {
        try
        {
            fileSystem.File.Delete(filePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The original failure matters more than a temporary file left behind
        }
    }

    // The file is read by people too, so it is indented; comments and trailing commas are skipped so hand-edited files still load
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };
}