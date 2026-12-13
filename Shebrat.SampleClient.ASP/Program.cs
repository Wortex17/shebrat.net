using Shebrat.SampleClient.ASP;
using Shebrat.SampleClient.ASP.Pages;
using Shebrat.Core.Hosting;
using Shebrat.Core.Logging;
using Shebrat.Core.Settings;

var builder = WebApplication.CreateBuilder(args);
var hostSettings = new ShebratHostSettings("shebrat-sample", ProfileEnvironmentVariable: "SHEBRAT_PROFILE");
builder.AddShebratLogging(args, hostSettings)
    .AddShebratSettingsSetup(args, hostSettings)
    .AddShebratSessionSetup(args, hostSettings)
    .AddShebratHostModuleSetup(out _)
    .AddShebratHostModule<HelloWorldModule>();

var app = builder.Build();
if (!app.TryCreateShebratSessions())
    return 1;
app.MapGet(HomePage.Path, HomePage.Get);
app.MapGet(SettingsPage.Path, SettingsPage.Get);
app.MapGet(SessionsPage.Path, SessionsPage.Get);
// Without antiforgery to keep the sample simple; other sites can post this form, so production servers should use antiforgery
app.MapPost(SettingsPage.Path, SettingsPage.Post).DisableAntiforgery();
app.MapPost(SettingsPage.SavePath, SettingsPage.PostSave).DisableAntiforgery();
app.Run();
return 0;
