using System.IO.Abstractions.TestingHelpers;
using Microsoft.Extensions.Hosting.Internal;
using Shebrat.Core.Hosting;
using Shebrat.Core.Sessions;

namespace Shebrat.Core.Tests.Sessions;

public class ProfileDataLocationProviderTests
{
    private const string HostName = "TestHost";
    private const string EngineName = "TestEngine";
    private const string ProfileName = "default";

    private readonly MockFileSystem _fileSystem = new();

    private ProfileDataLocationProviderService CreateProvider(string hostName = HostName, string? engineName = EngineName)
    {
        return new ProfileDataLocationProviderService(_fileSystem, new HostingEnvironment { ApplicationName = hostName }, engineName);
    }

    private static string UserDataPath(params string[] parts)
    {
        return Path.Combine([ShebratDataFolders.GetUserDataPath(), .. parts]);
    }

    private void CreateStateFolder(params string[] parts)
    {
        _fileSystem.Directory.CreateDirectory(UserDataPath(["testengine", "profiles", .. parts]));
    }

    [Fact]
    public void Provider_MapsEngineLocationsIntoProfileFolders()
    {
        Assert.True(CreateProvider().TryGetEngineLocations(ProfileName, out var locations));

        Assert.Equal(UserDataPath("testengine", "profiles", "default"), locations.FolderPath);
        Assert.Equal(UserDataPath("testengine", "profiles", "default", "settings.json"), locations.SettingsFilePath);
        Assert.Equal(UserDataPath("testengine", "profiles", "default", "session.json"), locations.SessionFilePath);
    }

    [Fact]
    public void Provider_MapsHostLocationsBelowProfileFolders()
    {
        Assert.True(CreateProvider().TryGetHostLocations(ProfileName, out var locations));

        Assert.Equal(UserDataPath("testengine", "profiles", "default", "hosts", "testhost"), locations.FolderPath);
        Assert.Equal(UserDataPath("testengine", "profiles", "default", "hosts", "testhost", "settings.json"), locations.SettingsFilePath);
        Assert.Equal(UserDataPath("testengine", "profiles", "default", "hosts", "testhost", "session.json"), locations.SessionFilePath);
    }

    [Fact]
    public void Provider_MapsHostStateBesideHostUserSettings()
    {
        Assert.True(CreateProvider("Sample.Host", "Sample-Engine").TryGetHostStateFilePath(out var filePath));

        Assert.Equal(UserDataPath("sample-engine", "hosts", "sample.host", "host-state.json"), filePath);
    }

    [Theory]
    [InlineData(HostName, null)]
    [InlineData(HostName, "bad/name")]
    [InlineData("bad/name", EngineName)]
    public void Provider_WithoutUsableNames_MapsNoHostState(string hostName, string? engineName)
    {
        Assert.False(CreateProvider(hostName, engineName).TryGetHostStateFilePath(out var filePath));
        Assert.Null(filePath);
    }

    [Fact]
    public void Provider_UsesLowercaseNames()
    {
        Assert.True(CreateProvider("Sample.Host", "Sample-Engine").TryGetHostLocations("Debug", out var locations));

        Assert.Equal(UserDataPath("sample-engine", "profiles", "debug", "hosts", "sample.host"), locations.FolderPath);
    }

    [Fact]
    public void Provider_KeepsProfilesApart()
    {
        var provider = CreateProvider();

        Assert.True(provider.TryGetEngineLocations("default", out var defaultLocations));
        Assert.True(provider.TryGetEngineLocations("debug", out var debugLocations));

        Assert.NotEqual(defaultLocations.SessionFilePath, debugLocations.SessionFilePath);
        Assert.NotEqual(defaultLocations.SettingsFilePath, debugLocations.SettingsFilePath);
    }

    [Fact]
    public void Provider_MapsLocationsOfOtherHosts()
    {
        Assert.True(CreateProvider().TryGetHostLocations(ProfileName, "Other.Host", out var locations));

        Assert.Equal(UserDataPath("testengine", "profiles", "default", "hosts", "other.host", "session.json"), locations.SessionFilePath);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bad/name")]
    public void Provider_WithUnusableOtherHostName_MapsNothing(string hostName)
    {
        Assert.False(CreateProvider().TryGetHostLocations(ProfileName, hostName, out _));
    }

    [Fact]
    public void Provider_WithoutState_FindsNoProfilesOrHosts()
    {
        var provider = CreateProvider();

        Assert.Empty(provider.FindProfileNames());
        Assert.Empty(provider.FindHostNames(ProfileName));
    }

    [Fact]
    public void Provider_FindsProfilesWithStateFoldersSorted()
    {
        CreateStateFolder("default");
        CreateStateFolder("debug");
        _fileSystem.AddFile(UserDataPath("testengine", "profiles", "notes.txt"), new MockFileData(""));

        Assert.Equal(["debug", "default"], CreateProvider().FindProfileNames());
    }

    [Fact]
    public void Provider_FindsHostsWithStateFoldersOfTheProfileSorted()
    {
        CreateStateFolder("default", "hosts", "sample-server");
        CreateStateFolder("default", "hosts", "sample-cli");
        CreateStateFolder("debug", "hosts", "sample-other");
        var provider = CreateProvider();

        Assert.Equal(["sample-cli", "sample-server"], provider.FindHostNames("default"));
        Assert.Equal(["sample-other"], provider.FindHostNames("debug"));
        Assert.Empty(provider.FindHostNames("unknown"));
    }

    [Fact]
    public void Provider_SkipsFoldersNotNamedAsItNamesThem()
    {
        CreateStateFolder("default");
        CreateStateFolder("Upper");
        CreateStateFolder("default", "hosts", "Upper.Host");

        var provider = CreateProvider();

        Assert.Equal(["default"], provider.FindProfileNames());
        Assert.Empty(provider.FindHostNames("default"));
    }

    [Fact]
    public void Provider_WithoutUsableEngineName_FindsNothing()
    {
        CreateStateFolder("default", "hosts", "testhost");

        var provider = CreateProvider(engineName: null);

        Assert.Empty(provider.FindProfileNames());
        Assert.Empty(provider.FindHostNames("default"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad/name")]
    [InlineData("..")]
    public void Provider_WithoutUsableEngineName_MapsNothing(string? engineName)
    {
        var provider = CreateProvider(engineName: engineName);

        Assert.False(provider.TryGetEngineLocations(ProfileName, out var engineLocations));
        Assert.Null(engineLocations);
        Assert.False(provider.TryGetHostLocations(ProfileName, out var hostLocations));
        Assert.Null(hostLocations);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad/name")]
    public void Provider_WithUnusableHostName_MapsOnlyEngineLocations(string hostName)
    {
        var provider = CreateProvider(hostName);

        Assert.True(provider.TryGetEngineLocations(ProfileName, out _));
        Assert.False(provider.TryGetHostLocations(ProfileName, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad/name")]
    [InlineData(".")]
    public void Provider_WithUnusableProfileName_MapsNothing(string profileName)
    {
        var provider = CreateProvider();

        Assert.False(provider.TryGetEngineLocations(profileName, out _));
        Assert.False(provider.TryGetHostLocations(profileName, out _));
    }
}