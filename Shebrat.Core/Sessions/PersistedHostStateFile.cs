using System.Diagnostics.CodeAnalysis;
using System.IO.Abstractions;

namespace Shebrat.Core.Sessions;

/// <summary>
/// Reads and writes the state a Host keeps across its Profiles, see <see cref="IProfileDataLocationProviderService.TryGetHostStateFilePath"/>
/// </summary>
public static class PersistedHostStateFile
{
    /// <returns><c>false</c> if there is no host state file</returns>
    /// <exception cref="InvalidDataException">The file does not hold a valid host state</exception>
    public static bool TryRead(IFileSystem fileSystem, string filePath, [NotNullWhen(true)] out PersistedHostState? state)
    {
        return JsonDataFile.TryRead(fileSystem, filePath, "host state", out state);
    }

    public static Task WriteAsync(IFileSystem fileSystem, string filePath, PersistedHostState state, CancellationToken cancellationToken = default)
    {
        return JsonDataFile.WriteAsync(fileSystem, filePath, state, cancellationToken);
    }
}