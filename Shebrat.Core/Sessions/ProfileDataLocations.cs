namespace Shebrat.Core.Sessions;

/// <summary>
/// Where a Profile keeps its data, either for all Hosts of the Engine or for one Host
/// </summary>
/// <param name="FolderPath">The folder of the data, eg. the settings, the session and caches</param>
/// <param name="SettingsFilePath">The file of the Profile's settings layer</param>
/// <param name="SessionFilePath">The file of the session's state</param>
public sealed record ProfileDataLocations(string FolderPath, string SettingsFilePath, string SessionFilePath);