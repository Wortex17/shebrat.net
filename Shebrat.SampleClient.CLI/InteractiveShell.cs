using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Shebrat.Core.Logging;
using Shebrat.Core.Sessions;
using Shebrat.Core.Settings;

namespace Shebrat.SampleClient.CLI;

/// <summary>
/// A simple action loop on the console: reads one action per line until <c>quit</c>, end of input or the host stops, eg. by Ctrl+C.
/// </summary>
public class InteractiveShell
{
    public const string LongOption = "--interactive";
    public const string ShortOption = "-i";

    public static bool IsRequested(IReadOnlyList<string> args)
    {
        return args.Contains(LongOption) || args.Contains(ShortOption);
    }

    public InteractiveShell(Assembly hostAssembly, IShebratSettingsService settings, IShebratSessionManager sessions)
    {
        _hostAssembly = hostAssembly;
        _settings = settings;
        _sessions = sessions;
        _actions = new Dictionary<string, ShellAction>(StringComparer.OrdinalIgnoreCase);
        AddAction(new ShellAction(["quit", "exit", "q"], "", "Quits the program", (_, _) => Task.FromResult(false)));
        AddAction(new ShellAction(["help", "?"], "", "Lists the actions", Sync(_ => WriteHelp())));
        AddAction(new ShellAction(["version"], "", "Shows version information", Sync(_ => WriteVersion())));
        AddAction(new ShellAction(["settings.list"], SettingsListUsage, "Lists the layers and how they are stored, then all settings with their values; -d also lists the layers that define them and the descriptions of declared settings; -a also lists declared settings that are not set", Sync(ListSettings)));
        AddAction(new ShellAction(["settings.get"], "<key>", "Shows the value of a setting", Sync(GetSetting)));
        AddAction(new ShellAction(["settings.resolve"], "<key>", "Shows the value of a setting, whether it is declared, and the layers that define it", Sync(ResolveSetting)));
        var defaultLayerName = settings.GetSettingsLayerStack().DefaultWritableLayer?.LayerName ?? "the default layer";
        AddAction(new ShellAction(["settings.set"], SettingSetUsage, $"Sets a setting in {defaultLayerName} or the given layer. Type auto (default) reads the value as JSON if possible, otherwise as text; str always as text", Sync(SetSetting)));
        AddAction(new ShellAction(["sessions.list"], "", "Lists the stored sessions of all Profiles, each Engine session with the Host sessions of its Profile below it; a Profile that a running Host holds is marked locked", Sync(_ => ListSessions())));
        AddAction(new ShellAction(["settings.save"], "", "Saves the persistable layers, so their settings are loaded on the next start", async (arguments, cancellationToken) => { await SaveSettingsAsync(arguments, cancellationToken); return true; }));
    }

    /// <param name="stoppingToken">Ends the loop, eg. <see cref="Microsoft.Extensions.Hosting.IHostApplicationLifetime.ApplicationStopping"/></param>
    public async Task RunAsync(CancellationToken stoppingToken)
    {
        Console.WriteLine("Interactive mode. Type 'help' for the actions, 'quit' or Ctrl+C to quit.");
        while (!stoppingToken.IsCancellationRequested)
        {
            Console.Write("> ");
            string? line;
            try
            {
                // Console.ReadLine cannot be cancelled, so the loop stops waiting for it instead
                line = await Task.Run(Console.ReadLine, CancellationToken.None).WaitAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine();
                return;
            }
            // End of input, eg. Ctrl+Z on Windows, Ctrl+D elsewhere, or input piped from a file
            if (line is null)
            {
                Console.WriteLine();
                return;
            }

            // Windows PowerShell 5.1 starts piped input with a byte order mark
            var parts = line.TrimStart('﻿').Split(' ', 2, SplitOptions);
            if (parts.Length == 0)
                continue;
            if (!_actions.TryGetValue(parts[0], out var action))
            {
                Console.WriteLine($"Unknown action '{parts[0]}'. Type 'help' for the actions.");
                continue;
            }
            bool keepRunning;
            try
            {
                keepRunning = await action.Run(parts.Length > 1 ? parts[1] : "", stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                Console.WriteLine();
                return;
            }
            if (!keepRunning)
                return;
        }
    }


    private const string SettingsListUsage = "[-d|--detailed] [-a|--all]";
    private const string SettingSetUsage = "[-l <layer>] [-t auto|str] <key> <value>";

    private const StringSplitOptions SplitOptions = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;

    private readonly Assembly _hostAssembly;
    private readonly IShebratSettingsService _settings;
    private readonly IShebratSessionManager _sessions;
    private readonly Dictionary<string, ShellAction> _actions;

    /// <param name="Arguments">How to write the arguments, for the help</param>
    /// <param name="Run">Gets the text after the action name. Returns false to quit the loop</param>
    private sealed record ShellAction(string[] Names, string Arguments, string Description, Func<string, CancellationToken, Task<bool>> Run);

    /// <summary>
    /// Runs <paramref name="action"/> as an action that keeps the loop running
    /// </summary>
    private static Func<string, CancellationToken, Task<bool>> Sync(Action<string> action)
    {
        return (arguments, _) =>
        {
            action(arguments);
            return Task.FromResult(true);
        };
    }

    private void AddAction(ShellAction action)
    {
        foreach (var name in action.Names)
            _actions.Add(name, action);
    }

    private void WriteHelp()
    {
        var usages = _actions.Values.Distinct().Select(action => (Usage: $"{string.Join(", ", action.Names)} {action.Arguments}".TrimEnd(), action.Description)).ToList();
        var usageWidth = usages.Max(entry => entry.Usage.Length);
        foreach (var (usage, description) in usages)
            Console.WriteLine($"  {usage.PadRight(usageWidth)}  {description}");
        Console.WriteLine($"  Layers, lowest priority first: {string.Join(", ", _settings.GetSettingsLayerStack().ReadableLayers.Select(DescribeLayer))}");
    }

    private void WriteVersion()
    {
        var coreAssembly = typeof(LogUtils).Assembly;
        Console.WriteLine($"  Host     {_hostAssembly.GetName().Name} {LogUtils.GetVersion(_hostAssembly)}");
        Console.WriteLine($"  Core     {coreAssembly.GetName().Name} {LogUtils.GetVersion(coreAssembly)}");
        Console.WriteLine($"  Runtime  {RuntimeInformation.FrameworkDescription} ({RuntimeInformation.RuntimeIdentifier})");
        Console.WriteLine($"  OS       {RuntimeInformation.OSDescription}");
    }

    private void ListSettings(string arguments)
    {
        var detailed = false;
        var all = false;
        foreach (var option in arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            switch (option)
            {
                case "-d" or "--detailed":
                    detailed = true;
                    break;
                case "-a" or "--all":
                    all = true;
                    break;
                default:
                    Console.WriteLine($"  Usage: settings.list {SettingsListUsage}");
                    return;
            }
        }

        WriteLayers();
        Console.WriteLine();
        var keySet = new HashSet<string>(StringComparer.Ordinal);
        _settings.FindReadableSettingsKeys(keySet);
        if (all)
            keySet.UnionWith(_settings.Registry.GetDeclarations().Select(declaration => declaration.Key));
        if (keySet.Count == 0)
        {
            Console.WriteLine(all ? "  No settings are set or declared" : "  No settings are set");
            return;
        }
        var keys = keySet.Order(StringComparer.Ordinal).ToList();
        var values = keys.ToDictionary(key => key, key => _settings.TryGetSettingValueRaw(key, out var rawValue) ? ToJson(rawValue) : "(not set)");
        if (!detailed)
        {
            var keyWidth = keys.Max(key => key.Length);
            foreach (var key in keys)
                Console.WriteLine($"  {key.PadRight(keyWidth)}  {values[key]}");
            return;
        }

        var keyLayers = _settings.GetSettingsLayerStack().FindReadableSettingsKeyLayers();
        WriteTable("  ", ["Key", "Value", "Layers", "Description"], keys.Select(key => new[]
        {
            key,
            values[key],
            keyLayers.TryGetValue(key, out var layers) ? string.Join(" < ", layers.Select(layer => layer.LayerName)) : "-",
            DescribeDeclaration(key),
        }).ToList());
    }

    private void ListSessions()
    {
        var sessions = _sessions.DiscoverSessions();
        if (sessions.EngineSessions.Count == 0)
        {
            Console.WriteLine("  No sessions are stored");
            return;
        }
        var rows = new List<string[]>();
        foreach (var engineSession in sessions.EngineSessions)
        {
            rows.Add(DescribeSession($"Profile {engineSession.ProfileName}{(engineSession.IsLocked ? " (locked)" : "")}", engineSession));
            rows.AddRange(sessions.GetHostSessions(engineSession).Select(hostSession => DescribeSession($"  Host {hostSession.HostName}", hostSession)));
        }
        WriteTable("  ", ["Session", "Id", "Created", "Last started", "Current"], rows);
        foreach (var session in sessions.EngineSessions.Concat<DiscoveredSessionBase>(sessions.HostSessions).Where(session => session.ReadError is not null))
            Console.WriteLine($"  Unreadable: {session.ReadError}");
    }

    private static string[] DescribeSession(string name, DiscoveredSessionBase session)
    {
        if (session.Info is not { } info)
            return [name, session.ReadError is null ? "(no session file)" : "(unreadable)", "-", "-", "-"];
        return [name, info.Id.ToString(), FormatTime(info.CreatedAt), info.LastStartedAt is { } lastStartedAt ? FormatTime(lastStartedAt) : "-", YesNo(session.IsCurrent)];
    }

    private static string FormatTime(DateTimeOffset time)
    {
        return time.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
    }

    private void WriteLayers()
    {
        var rows = SettingsLayerInspection.Inspect(_settings.GetSettingsLayerStack().ReadableLayers).Select(layer => new[]
        {
            layer.LayerName,
            YesNo(layer.IsWritable),
            YesNo(layer.IsReadOnly),
            YesNo(layer.IsMemoryOnly),
            YesNo(layer.IsPersistable),
            layer.PersistorLocation is null ? "-" : YesNo(layer.IsPersistorReadOnly),
            layer.PersistorLocation ?? "-",
        }).ToList();
        Console.WriteLine("  Layers, lowest priority first:");
        WriteTable("    ", ["Layer", "Writable", "Read-only", "Memory-only", "Persistable", "Read-only storage", "Storage"], rows);
    }

    private static void WriteTable(string indent, string[] headers, List<string[]> rows)
    {
        var widths = headers.Select((header, column) => rows.Select(row => row[column].Length).Append(header.Length).Max()).ToArray();
        foreach (var row in rows.Prepend(headers))
            Console.WriteLine($"{indent}{string.Join("  ", row.Select((cell, column) => cell.PadRight(widths[column]))).TrimEnd()}");
    }

    private string DescribeDeclaration(string key)
    {
        if (!_settings.Registry.TryGetDeclaration(key, out var declaration))
            return "(not declared)";
        return declaration.Description ?? "-";
    }

    private static string YesNo(bool value)
    {
        return value ? "yes" : "no";
    }

    private void GetSetting(string arguments)
    {
        if (!TrySplitArguments(arguments, 1, "settings.get <key>", out var parts))
            return;
        var key = parts[0];
        Console.WriteLine(_settings.TryGetSettingValueRaw(key, out var rawValue) ? $"  {key} = {ToJson(rawValue)}" : $"  {key} is not set");
    }

    private void ResolveSetting(string arguments)
    {
        if (!TrySplitArguments(arguments, 1, "settings.resolve <key>", out var parts))
            return;
        var resolved = _settings.GetSettingsLayerStack().Resolve(parts[0]);
        var declared = resolved.IsDeclared ? $"yes, {resolved.Declaration.Description ?? "without description"}" : "no";
        if (!resolved.TryGetValueRaw(out var rawValue))
        {
            Console.WriteLine($"  {resolved.Key} is not set in any layer");
            Console.WriteLine($"  Declared: {declared}");
            return;
        }
        Console.WriteLine($"  {resolved.Key} = {ToJson(rawValue)}");
        Console.WriteLine($"  Declared: {declared}");
        Console.WriteLine("  Layers:");
        var layerNameWidth = resolved.Layers.Max(entry => entry.Layer.LayerName.Length);
        foreach (var entry in resolved.Layers)
        {
            // The layers' current values, the resolved value above was taken before
            var layerValue = entry.Layer.TryGetSettingValueRaw(resolved.Key, out var layerRawValue) ? ToJson(layerRawValue) : "(removed since)";
            var decides = ReferenceEquals(entry.Layer, resolved.Layers[^1].Layer) ? "  <- decides" : "";
            Console.WriteLine($"    {entry.Layer.LayerName.PadRight(layerNameWidth)}  {entry.Instruction}  {layerValue}{decides}");
        }
    }

    private void SetSetting(string arguments)
    {
        const string usage = $"settings.set {SettingSetUsage}";
        // Without -l, the stack's default writable layer
        string? layerName = null;
        Func<string, JsonNode?> parseValue = SettingsCliUtils.ParseValue;
        // Options come first, in any order; the first other word is the key
        while (true)
        {
            var option = arguments.Split(' ', 2, SplitOptions);
            if (option.Length == 0 || option[0] is not ("-l" or "--layer" or "-t" or "--type"))
                break;
            if (!TrySplitArguments(option.Length > 1 ? option[1] : "", 2, usage, out var optionParts))
                return;
            arguments = optionParts[1];
            if (option[0] is "-l" or "--layer")
            {
                layerName = optionParts[0];
                continue;
            }
            switch (optionParts[0].ToLowerInvariant())
            {
                case "auto":
                    parseValue = SettingsCliUtils.ParseValue;
                    break;
                case "str":
                    parseValue = text => JsonValue.Create(text);
                    break;
                default:
                    Console.WriteLine($"  Unknown type '{optionParts[0]}'. Use auto or str.");
                    return;
            }
        }
        if (!TrySplitArguments(arguments, 2, usage, out var parts))
            return;
        var (key, value) = (parts[0], parts[1]);
        var stack = _settings.GetSettingsLayerStack();
        var writableLayerNames = string.Join(", ", stack.WritableLayers.Where(layer => !layer.IsReadOnly).Select(layer => layer.LayerName));
        IWritableSettingsLayer? targetLayer;
        if (layerName is null)
        {
            targetLayer = stack.DefaultWritableLayer;
            if (targetLayer is null)
            {
                Console.WriteLine($"  There is no default layer to write to. Name one with -l <layer>. Writable layers: {writableLayerNames}");
                return;
            }
        }
        else if (!stack.TryGetWritableLayer(layerName, out targetLayer))
        {
            Console.WriteLine($"  There is no writable layer named '{layerName}'. Writable layers: {writableLayerNames}");
            return;
        }
        if (targetLayer.IsReadOnly)
        {
            Console.WriteLine($"  The layer {targetLayer.LayerName} is read-only. Writable layers: {writableLayerNames}");
            return;
        }
        var rawValue = parseValue(value);
        if (layerName is null)
            stack.SetSettingValueRaw(key, rawValue);
        else
            stack.SetSettingValueRawOnLayer(layerName, key, rawValue);
        Console.WriteLine($"  Set {key} = {ToJson(rawValue)} in {targetLayer.LayerName}");
        if (!ReferenceEquals(stack.Resolve(key).Layers[^1].Layer, targetLayer))
            Console.WriteLine($"  Note: a higher layer defines {key} as well and hides this value. See 'settings.resolve {key}'.");
    }

    private async Task SaveSettingsAsync(string arguments, CancellationToken cancellationToken)
    {
        if (arguments.Length > 0)
        {
            Console.WriteLine("  Usage: settings.save");
            return;
        }
        var layerNames = string.Join(", ", _settings.GetPersistableLayers().Select(layer => layer.LayerName));
        if (layerNames.Length == 0)
        {
            Console.WriteLine("  No layer is persistable, nothing was saved");
            return;
        }
        try
        {
            await _settings.SaveAsync(cancellationToken);
            Console.WriteLine($"  Saved {layerNames}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The other layers are still saved when one fails
            Console.WriteLine($"  Could not save all of {layerNames}: {exception.Message}");
        }
    }

    /// <summary>
    /// Splits <paramref name="arguments"/> at spaces into exactly <paramref name="count"/> parts; the last part keeps its inner spaces.
    /// </summary>
    private static bool TrySplitArguments(string arguments, int count, string usage, out string[] parts)
    {
        parts = arguments.Split(' ', count, SplitOptions);
        if (parts.Length == count)
            return true;
        Console.WriteLine($"  Usage: {usage}");
        return false;
    }

    private static string ToJson(JsonNode? rawValue)
    {
        return rawValue?.ToJsonString() ?? "null";
    }

    private static string DescribeLayer(IReadableSettingsLayer layer)
    {
        return layer is IWritableSettingsLayer ? layer.LayerName : $"{layer.LayerName} (read-only)";
    }
}