namespace Shebrat.SampleClient.ASP.Pages;

public static class HomePage
{
    public const string Path = "/";

    public static IResult Get()
    {
        return PageLayout.Render("Shebrat ASP sample", $"""
            <h1>Hello World!</h1>
            <p><a href="{SettingsPage.Path}">Settings</a></p>
            <p><a href="{SessionsPage.Path}">Sessions</a></p>
            """);
    }
}