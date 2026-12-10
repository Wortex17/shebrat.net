using System.Diagnostics.CodeAnalysis;

namespace Shebrat.Core.Hosting;

public class ShebratHostModuleSet : IShebratHostModuleSet
{
    public IReadOnlyList<IShebratHostModule> Modules => _modules;
    public bool IsLocked => _isLocked;

    public void Lock(string lockReason)
    {
        _isLocked = true;
        _lockReason = lockReason;
    }
    
    public bool AddModule<TModule>([NotNullWhen(true)] out IShebratHostModule? addedModule) where TModule : IShebratHostModule, new()
    {
        addedModule = null;
        if(_isLocked)
            throw new Exception($"Module {typeof(TModule).Name} cannot be added to {this}, set is already locked (${_lockReason}).");
        if (_modules.Any(module => module is TModule))
            return false;
        addedModule = new TModule();
        return AddModuleInstance(addedModule);
    }
    
    public bool AddModuleInstance(IShebratHostModule moduleInstance)
    {
        if(_isLocked)
            throw new Exception($"Module {moduleInstance} cannot be added to {this}, set is already locked (${_lockReason}).");
        if (_modules.Contains(moduleInstance))
            return false;
        _modules.Add(moduleInstance);
        return true;
    }

    private bool _isLocked = false;
    private string? _lockReason = null;
    private readonly List<IShebratHostModule> _modules = new List<IShebratHostModule>();
}