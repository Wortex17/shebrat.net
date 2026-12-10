using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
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
        this.AddShebratHostModule(hostModuleInstance);
        return this;
    }
    
    public ShebratHostBuilder AddHostModule<TModule>() where TModule : IShebratHostModule, new()
    {
        this.AddShebratHostModule<TModule>();
        return this;
    }

    public void Initialize()
    {
        if (_isInitialized)
            throw new InvalidOperationException("The host was initialized already. Create a new builder for another runtime.");
        _isInitialized = true;
        
        _modules.Lock("HostBuilder is initialized");
    }
    
    public IHost Build()
    {
        if(!_isInitialized)
            Initialize();
        if (_isBuilt)
            throw new InvalidOperationException("The host was built already. Create a new builder for another runtime.");
        _isBuilt = true;
        _modules.Lock("Host is built");
        return _inner.Build();
    }
    
    private ShebratHostBuilder(string[] args, ShebratHostSettings settings)
    {
        Settings = settings;
        _inner = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { Args = args });
        _modules = ShebratHostingExtensions.GetOrAddShebratHostModuleSet(Services);
        this.AddShebratLogging(args, Settings);
    }

    private readonly HostApplicationBuilder _inner;
    private readonly IShebratHostModuleSet _modules;
    
    private bool _isInitialized;
    private bool _isBuilt;
}