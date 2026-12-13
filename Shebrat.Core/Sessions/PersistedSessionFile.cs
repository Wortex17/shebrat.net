using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;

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
        if (!JsonDataFile.TryRead(fileSystem, filePath, "session", out info))
            return false;
        if (info.Id == Guid.Empty)
            throw new InvalidDataException($"The session file '{filePath}' has no id");
        return true;
    }

    public static Task WriteAsync(IFileSystem fileSystem, string filePath, PersistedSessionInfo info, CancellationToken cancellationToken = default)
    {
        return JsonDataFile.WriteAsync(fileSystem, filePath, info, cancellationToken);
    }
}