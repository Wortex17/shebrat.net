namespace Shebrat.Core.Hosting;

public interface IShebratHostModuleSet
{
    public IReadOnlyList<IShebratHostModule> Modules { get; }
    public bool IsLocked { get; }
    public void Lock(string lockReason);

    public void AddModule<TModule>() where TModule : IShebratHostModule, new();
    public void AddModuleInstance(IShebratHostModule moduleInstance);
}