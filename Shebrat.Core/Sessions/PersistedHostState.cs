namespace Shebrat.Core.Sessions;

/// <summary>
/// What a Host keeps across its Profiles, see <see cref="IProfileDataLocationProviderService.TryGetHostStateFilePath"/>
/// </summary>
/// <param name="LastProfileName">The Profile the Host ran in last, chosen again by <see cref="LaunchProfileSelectorService.LastProfileSelector"/></param>
public sealed record PersistedHostState(string? LastProfileName);