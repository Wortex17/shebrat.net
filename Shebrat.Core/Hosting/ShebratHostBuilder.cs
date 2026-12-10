using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.Metrics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.IO.Abstractions;
using Shebrat.Core.Logging;

namespace Shebrat.Core.Hosting;

/// <summary>
/// Builds a Shebrat host runtime as .NET Generic Host. <see cref="CreateBarebones"/> is the barebones setup with the Core services only,
/// which <c>BroncoRT.CreateCommonBuilder</c> extends to the default setup.
/// </summary>
public class ShebratHostBuilder : IHostApplicationBuilder
{
    public IDictionary<object, object> Properties => ((IHostApplicationBuilder)_inner).Properties;

    public IConfigurationManager Configuration => _inner.Configuration;

    public IHostEnvironment Environment => _inner.Environment;

    public ILoggingBuilder Logging => _inner.Logging;

    public IMetricsBuilder Metrics => _inner.Metrics;

    public IServiceCollection Services => _inner.Services;
    
    public ShebratHostSettings Settings { get; }
    
    public IReadOnlyList<IShebratHostModule> Modules => _modules.Modules;
    
    public static ShebratHostBuilder CreateBarebones(string[] args, ShebratHostSettings? settings = null)
    {
        return new ShebratHostBuilder(args, settings ?? ShebratHostSettings.Default);
    }
    
    public void ConfigureContainer<TContainerBuilder>(IServiceProviderFactory<TContainerBuilder> factory, Action<TContainerBuilder>? configure = null) where TContainerBuilder : notnull
    {
        _inner.ConfigureContainer(factory, configure);
    }
    
    public ShebratHostBuilder AddHostModule(IShebratHostModule hostModuleInstance)
    {
        _modules.AddModuleInstance(hostModuleInstance);
        return this;
    }
    
    public ShebratHostBuilder AddHostModule<TModule>() where TModule : IShebratHostModule, new()
    {
        _modules.AddModule<TModule>();
        return this;
    }

    public void Initialize()
    {
        if (_isInitialized)
            throw new InvalidOperationException("The host was initialized already. Create a new builder for another runtime.");
        _isInitialized = true;
        
        _modules.Lock("HostBuilder is initialized");

        _inner.Logging.AddConfiguration(_loggingConfiguration).AddConsole().AddDebug();
    }
    
    public IHost Build()
    {
        if(!_isInitialized)
            Initialize();
        if (_isBuilt)
            throw new InvalidOperationException("The host was built already. Create a new builder for another runtime.");
        _isBuilt = true;
        _modules.Lock("Host is built");
        AddCoreServices();
        try
        {
            return _inner.Build();
        }
        finally
        {
            // From now on the host logs
            _bootstrapLoggerFactory.Dispose();
        }
    }
    
    private ShebratHostBuilder(string[] args, ShebratHostSettings settings)
    {
        Settings = settings;

        // Let the default console module parse the command line arguments to configure the logger
        _loggingConfiguration = LoggingCliUtils.ReadConfiguration(args, CreateLoggingDefaults(Settings), out var loggingConfigErrors);
        _bootstrapLoggerFactory = LoggerFactory.Create(ConfigureLogging);
        //_bootstrapLoggerFactory = LoggerFactory.Create(builder => builder.AddSimpleConsole(options => options.SingleLine = true).AddDebug());
        ILogger bootstrapLogger = _bootstrapLoggerFactory.CreateLogger<ShebratHostBuilder>();
        LogUtils.LogListWithPrefixes(bootstrapLogger, "Skipped a command line option: ", [.. loggingConfigErrors]);
        _inner = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { Args = args });
        _modules = new ShebratHostModuleSet();
    }
    
    private void ConfigureLogging(ILoggingBuilder logging)
    {
        logging.AddConfiguration(_loggingConfiguration).AddConsole().AddDebug();
    }

    private static Dictionary<string, string?> CreateLoggingDefaults(ShebratHostSettings settings)
    {
        var defaults = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Console:LogToStandardErrorThreshold"] = settings.StandardErrorThreshold.ToString(),
        };
        foreach (var (key, value) in settings.LoggingDefaults ?? new Dictionary<string, string?>())
            defaults[key] = value;
        return defaults;
    }

    private void AddCoreServices()
    {
        var services = _inner.Services;
        services.TryAddSingleton<IFileSystem>(_ => new FileSystem());
        services.TryAddSingleton<IShebratHostModuleRunner>(p => new ShebratHostModuleRunner(_modules.Modules, p, p.GetRequiredService<ILogger<ShebratHostModuleRunner>>()));
        services.AddHostedService(p => p.GetRequiredService<IShebratHostModuleRunner>());
    }

    private readonly HostApplicationBuilder _inner;
    private readonly IConfiguration _loggingConfiguration;
    private readonly ILoggerFactory _bootstrapLoggerFactory;
    private readonly ShebratHostModuleSet _modules;
    
    private bool _isInitialized;
    private bool _isBuilt;
}