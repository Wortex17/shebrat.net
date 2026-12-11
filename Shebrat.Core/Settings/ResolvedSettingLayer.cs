namespace Shebrat.Core.Settings;

public readonly record struct ResolvedSettingLayer(IReadableSettingsLayer Layer, SettingLayerInstruction Instruction);