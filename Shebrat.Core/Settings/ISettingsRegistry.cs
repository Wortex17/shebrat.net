using System.Diagnostics.CodeAnalysis;

namespace Shebrat.Core.Settings;

/// <summary>
/// Knows the settings that exist by their declarations, including those no layer sets.
/// Keys are compared ordinally, like in the layers.
/// </summary>
public interface ISettingsRegistry
{
    /// <exception cref="InvalidOperationException">The key is declared already; check with <see cref="IsDeclared"/> first to avoid it</exception>
    void Declare(SettingDeclaration declaration);

    bool IsDeclared(string key);

    bool TryGetDeclaration(string key, [NotNullWhen(true)] out SettingDeclaration? declaration);

    /// <returns>A snapshot, ordered by key</returns>
    List<SettingDeclaration> GetDeclarations();
}