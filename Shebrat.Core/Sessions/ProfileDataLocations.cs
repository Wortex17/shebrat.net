namespace Shebrat.Core.Sessions;

/// <summary>
/// Where a Profile keeps its data, either for all Hosts of the Engine or for one Host
/// </summary>
/// <param name="DataFolderPath">The folder of the data that may roam with the HostUser, eg. the settings</param>
/// <param name="StateFolderPath">The folder of the state that stays on the machine, eg. the session and caches</param>
/// <param name="SettingsFilePath">The file of the Profile's settings layer</param>
/// <param name="SessionFilePath">The file of the session's state</param>
public sealed record ProfileDataLocations(string DataFolderPath, string StateFolderPath, string SettingsFilePath, string SessionFilePath);