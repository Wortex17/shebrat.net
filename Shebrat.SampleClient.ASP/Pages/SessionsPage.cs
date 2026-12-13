using System.Text;
using Shebrat.Core.Sessions;
using static Shebrat.SampleClient.ASP.Pages.PageLayout;

namespace Shebrat.SampleClient.ASP.Pages;

public static class SessionsPage
{
    public const string Path = "/sessions";

    /// <summary>
    /// Lists the stored sessions of all Profiles, each Engine session with the Host sessions of its Profile below it,
    /// like the CLI sample's <c>sessions.list</c>
    /// </summary>
    public static IResult Get(IShebratSessionManager sessionManager)
    {
        var sessions = sessionManager.DiscoverSessions();
        var body = new StringBuilder();
        body.AppendLine($"""<p><a href="{HomePage.Path}">Back to the home page</a></p>""");
        body.AppendLine("<h1>Sessions</h1>");
        if (sessions.EngineSessions.Count == 0)
        {
            body.AppendLine("<p>No sessions are stored</p>");
            return Render("Sessions - Shebrat ASP sample", body.ToString());
        }

        body.AppendLine("<table>");
        body.AppendLine("<thead><tr><th>Session</th><th>Id</th><th>Created</th><th>Last started</th><th>Current</th></tr></thead>");
        body.AppendLine("<tbody>");
        foreach (var engineSession in sessions.EngineSessions)
        {
            AppendSessionRow(body, $"Profile {engineSession.ProfileName}{(engineSession.IsLocked ? " (locked)" : "")}", engineSession, false);
            foreach (var hostSession in sessions.GetHostSessions(engineSession))
                AppendSessionRow(body, $"Host {hostSession.HostName}", hostSession, true);
        }
        body.AppendLine("</tbody>");
        body.AppendLine("</table>");
        return Render("Sessions - Shebrat ASP sample", body.ToString());
    }

    private static void AppendSessionRow(StringBuilder body, string name, DiscoveredSessionBase session, bool isNested)
    {
        var nameCell = isNested ? $"""<td style="padding-left: 2rem">{Encode(name)}</td>""" : $"<td><strong>{Encode(name)}</strong></td>";
        if (session.Info is not { } info)
        {
            var state = session.ReadError is null ? "(no session file)" : $"(unreadable: {session.ReadError})";
            body.AppendLine($"""<tr>{nameCell}<td colspan="4">{Encode(state)}</td></tr>""");
            return;
        }
        var lastStartedAt = info.LastStartedAt is { } time ? FormatTime(time) : "-";
        body.AppendLine($"<tr>{nameCell}<td><code>{info.Id}</code></td><td>{FormatTime(info.CreatedAt)}</td><td>{lastStartedAt}</td><td>{(session.IsCurrent ? "yes" : "no")}</td></tr>");
    }

    private static string FormatTime(DateTimeOffset time)
    {
        return Encode(time.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"));
    }
}