namespace Shebrat.Core.Settings;

public interface IPersistableSettings : IWritableSettings
{
    Task SaveAsync(CancellationToken cancellationToken = default);
}