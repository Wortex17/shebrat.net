using System.Reflection;
using System.Runtime.InteropServices;
using Shebrat.Core.Logging;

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

    public InteractiveShell(Assembly hostAssembly)
    {
        _hostAssembly = hostAssembly;
        _actions = new Dictionary<string, ShellAction>(StringComparer.OrdinalIgnoreCase);
        AddAction(new ShellAction(["quit", "exit", "q"], "Quits the program", () => false));
        AddAction(new ShellAction(["help", "?"], "Lists the actions", () => { WriteHelp(); return true; }));
        AddAction(new ShellAction(["version"], "Shows version information", () => { WriteVersion(); return true; }));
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
            var name = line.TrimStart('\uFEFF').Trim();
            if (name.Length == 0)
                continue;
            if (!_actions.TryGetValue(name, out var action))
            {
                Console.WriteLine($"Unknown action '{name}'. Type 'help' for the actions.");
                continue;
            }
            if (!action.Run())
                return;
        }
    }

    private readonly Assembly _hostAssembly;
    private readonly Dictionary<string, ShellAction> _actions;

    /// <param name="Run">Returns false to quit the loop</param>
    private sealed record ShellAction(string[] Names, string Description, Func<bool> Run);

    private void AddAction(ShellAction action)
    {
        foreach (var name in action.Names)
            _actions.Add(name, action);
    }

    private void WriteHelp()
    {
        foreach (var action in _actions.Values.Distinct())
            Console.WriteLine($"  {string.Join(", ", action.Names),-16} {action.Description}");
    }

    private void WriteVersion()
    {
        var coreAssembly = typeof(LogUtils).Assembly;
        Console.WriteLine($"  Host     {_hostAssembly.GetName().Name} {LogUtils.GetVersion(_hostAssembly)}");
        Console.WriteLine($"  Core     {coreAssembly.GetName().Name} {LogUtils.GetVersion(coreAssembly)}");
        Console.WriteLine($"  Runtime  {RuntimeInformation.FrameworkDescription} ({RuntimeInformation.RuntimeIdentifier})");
        Console.WriteLine($"  OS       {RuntimeInformation.OSDescription}");
    }
}