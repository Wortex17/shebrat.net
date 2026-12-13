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

    private static string UserStatePath(params string[] parts)
    {
        return Path.Combine([ShebratDataFolders.GetUserStatePath(), .. parts]);
    }

    [Fact]
    public void Provider_MapsEngineLocationsIntoProfileFolders()
    {
        Assert.True(CreateProvider().TryGetEngineLocations(ProfileName, out var locations));

        Assert.Equal(UserDataPath("testengine", "profiles", "default"), locations.DataFolderPath);
        Assert.Equal(UserStatePath("testengine", "profiles", "default"), locations.StateFolderPath);
        Assert.Equal(UserDataPath("testengine", "profiles", "default", "settings.json"), locations.SettingsFilePath);
        Assert.Equal(UserStatePath("testengine", "profiles", "default", "session.json"), locations.SessionFilePath);
    }

    [Fact]
    public void Provider_MapsHostLocationsBelowProfileFolders()
    {
        Assert.True(CreateProvider().TryGetHostLocations(ProfileName, out var locations));

        Assert.Equal(UserDataPath("testengine", "profiles", "default", "hosts", "testhost"), locations.DataFolderPath);
        Assert.Equal(UserStatePath("testengine", "profiles", "default", "hosts", "testhost"), locations.StateFolderPath);
        Assert.Equal(UserDataPath("testengine", "profiles", "default", "hosts", "testhost", "settings.json"), locations.SettingsFilePath);
        Assert.Equal(UserStatePath("testengine", "profiles", "default", "hosts", "testhost", "session.json"), locations.SessionFilePath);
    }

    [Fact]
    public void Provider_UsesLowercaseNames()
    {
        Assert.True(CreateProvider("Sample.Host", "Sample-Engine").TryGetHostLocations("Debug", out var locations));

        Assert.Equal(UserDataPath("sample-engine", "profiles", "debug", "hosts", "sample.host"), locations.DataFolderPath);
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