using Microsoft.Extensions.DependencyInjection;
using Shebrat.Core.Settings.Defaults;

namespace Shebrat.Core.Settings;

public class ShebratDefaultSettingsFactoryService : IShebratDefaultSettingsFactoryService
{
    public bool RegisterDefaultSettingsFactory<TFactory>() where TFactory : class, IDefaultSettingsFactory
    {
        lock (_lock)
        {
            if (_isSetUp)
                throw new InvalidOperationException($"The default settings factory {typeof(TFactory).Name} cannot be registered, the default settings were set up already.");
            if (_factoryTypes.Contains(typeof(TFactory)))
                return false;
            _factoryTypes.Add(typeof(TFactory));
            return true;
        }
    }

    public void SetupDefaultSettings(IServiceProvider services, IWritableSettingsLayer layer)
    {
        Type[] factoryTypes;
        lock (_lock)
        {
            _isSetUp = true;
            factoryTypes = [.. _factoryTypes];
        }
        foreach (var factoryType in factoryTypes)
        {
            var factory = (IDefaultSettingsFactory)ActivatorUtilities.CreateInstance(services, factoryType);
            try
            {
                factory.SetupDefaultSettings(layer);
            }
            finally
            {
                // Created here rather than by the scope, so the scope would not dispose it
                (factory as IDisposable)?.Dispose();
            }
        }
    }

    private readonly Lock _lock = new();
    private readonly List<Type> _factoryTypes = [];
    private bool _isSetUp;
}