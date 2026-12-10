using Shebrat.Core.Hosting;

namespace Shebrat.LP;

/// <summary>
/// The common setup of a Shebrat launchpad runtime containing common modules form the Core
/// </summary>
public static class ShebratLaunchpad
{
    public static ShebratHostBuilder CreateCommonBuilder(string[] args, ShebratHostSettings? settings = null)
    {
        return ShebratHostBuilder.CreateBarebones(args, settings);
    }
}
