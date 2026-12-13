namespace Shebrat.Core.Sessions;

/// <summary>
/// Removes Profiles that are not meant to outlive their runs, eg. temporary ones
/// </summary>
public interface IProfileCleanupService
{
    /// <summary>
    /// Removes the temporary Profiles that no <see cref="IHostRuntimeSession"/> runs in, see <see cref="LaunchProfileSelectorService.TemporaryProfileSelector"/>
    /// </summary>
    public void CleanUpTemporaryProfiles();
}