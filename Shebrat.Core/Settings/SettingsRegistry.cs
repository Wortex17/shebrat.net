using System.Diagnostics.CodeAnalysis;

namespace Shebrat.Core.Settings;

public class SettingsRegistry : ISettingsRegistry
{
    public void Declare(SettingDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        lock (_lock)
        {
            if (!_declarations.TryAdd(declaration.Key, declaration))
                throw new InvalidOperationException($"The setting '{declaration.Key}' is declared already");
        }
    }

    public bool IsDeclared(string key)
    {
        return TryGetDeclaration(key, out _);
    }

    public bool TryGetDeclaration(string key, [NotNullWhen(true)] out SettingDeclaration? declaration)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (_lock)
            return _declarations.TryGetValue(key, out declaration);
    }

    public List<SettingDeclaration> GetDeclarations()
    {
        lock (_lock)
            return [.. _declarations.Values.OrderBy(declaration => declaration.Key, StringComparer.Ordinal)];
    }

    private readonly Lock _lock = new();
    private readonly Dictionary<string, SettingDeclaration> _declarations = new(StringComparer.Ordinal);
}