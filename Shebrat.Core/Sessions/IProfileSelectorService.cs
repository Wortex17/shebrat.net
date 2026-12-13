namespace Shebrat.Core.Sessions;

/// <summary>
/// Chooses the Profile the Host runs in, before any of its sessions or settings are loaded, see <c>docs/ApplicationStructure.md</c>
/// </summary>
public interface IProfileSelectorService
{
    /// <returns>The name of the Profile; it is created on its first use</returns>
    public string SelectProfileName();
}