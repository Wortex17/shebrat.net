using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;
using System.Text.Json;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Reads and writes the small JSON files that the sessions and the Hosts keep their state in
/// </summary>
internal static class JsonDataFile
{
    /// <param name="kind">What the file holds, eg. <c>session</c>, to name it in errors</param>
    /// <returns><c>false</c> if there is no file</returns>
    /// <exception cref="InvalidDataException">The file does not hold a valid <typeparamref name="T"/></exception>
    public static bool TryRead<T>(IFileSystem fileSystem, string filePath, string kind, [NotNullWhen(true)] out T? value) where T : class
    {
        value = null;
        if (!fileSystem.File.Exists(filePath))
            return false;

        var json = fileSystem.File.ReadAllText(filePath);
        try
        {
            value = JsonSerializer.Deserialize<T>(json, JsonOptions)
                ?? throw new InvalidDataException($"The {kind} file '{filePath}' holds no {kind}");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The {kind} file '{filePath}' is not valid: {exception.Message}", exception);
        }
        return true;
    }

    public static async Task WriteAsync<T>(IFileSystem fileSystem, string filePath, T value, CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.Serialize(value, JsonOptions);
        var directory = fileSystem.Path.GetDirectoryName(filePath)!;
        fileSystem.Directory.CreateDirectory(directory);
        // Writing a temporary file first and then replacing the file with it keeps the state stored before if the save fails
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

    // The files are read by people too, so they are indented; comments and trailing commas are skipped so hand-edited files still load
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };
}