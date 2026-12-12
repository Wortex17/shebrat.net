using Shebrat.SampleClient.ASP;
using Shebrat.Core.Hosting;
using Shebrat.Core.Logging;

var builder = WebApplication.CreateBuilder(args);
builder.AddShebratLogging(args)
    .AddShebratSessionSetup()
    .AddShebratHostModuleSetup(out _)
    .AddShebratHostModule<HelloWorldModule>();

var app = builder.Build();
app.MapGet("/", () => "Hello World!");
app.Run();
