using System.Diagnostics.CodeAnalysis;

namespace Shebrat.Core.Hosting;

public interface IShebratHostModuleSet
{
    public IReadOnlyList<IShebratHostModule> Modules { get; }
    public bool IsLocked { get; }
    public void Lock(string lockReason);

    /// <returns>Whether the module was added, ie. there was none of this type yet</returns>
    public bool AddModule<TModule>([NotNullWhen(true)] out IShebratHostModule? addedModule) where TModule : IShebratHostModule, new();
    /// <returns>Whether the module was added, ie. the set did not contain it yet</returns>
    public bool AddModuleInstance(IShebratHostModule moduleInstance);
}