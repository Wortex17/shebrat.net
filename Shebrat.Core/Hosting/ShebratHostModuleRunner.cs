using Microsoft.Extensions.Logging;

namespace Shebrat.Core.Hosting;

public class ShebratHostModuleRunner : IShebratHostModuleRunner
{
    public IReadOnlyList<IShebratHostModule> Modules => _modules;

    public ShebratHostModuleRunner(IReadOnlyList<IShebratHostModule> modules, IServiceProvider services, ILogger<ShebratHostModuleRunner> logger)
    {
        _modules.AddRange(modules);
        _services = services;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var module in Modules)
        {
            _logger.LogDebug("Starting the module {ModuleName}", module.GetType().Name);
            try
            {
                await module.StartAsync(_services, cancellationToken);
            }
            catch (Exception exception)
            {
                _logger.LogCritical(exception, "The module {ModuleName} failed to start", module.GetType().Name);
                throw;
            }
            _startedModules.Add(module);
        }
        _logger.LogDebug("Started {ModuleCount} modules", Modules.Count);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        // Reverse order, so modules stop before those they may depend on
        for (var index = _startedModules.Count - 1; index >= 0; index--)
        {
            var module = _startedModules[index];
            try
            {
                await module.StopAsync(cancellationToken);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "The module {ModuleName} failed to stop", module.GetType().Name);
            }
        }
        _startedModules.Clear();
    }

    private readonly List<IShebratHostModule> _modules = [];
    private readonly List<IShebratHostModule> _startedModules = [];
    private readonly IServiceProvider _services;
    private readonly ILogger _logger;
}