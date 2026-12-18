using Conduit.Data;
using Conduit.Engine;
using Conduit.Server.Components;
using Conduit.Server.Services;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Structured logging from the first line, so a failure during startup is captured the
// same way as one during a run.
builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File(
        Path.Combine(AppContext.BaseDirectory, "logs", "conduit-.log"),
        rollingInterval: Serilog.RollingInterval.Day,
        retainedFileCountLimit: 14));

var connectionString = builder.Configuration.GetConnectionString("Conduit")
                       ?? $"Data Source={Path.Combine(AppContext.BaseDirectory, "conduit.db")}";

builder.Services.AddDbContext<ConduitDbContext>(options => options.UseSqlite(connectionString));

// The tool catalogue is immutable for the process lifetime, so one instance is shared.
builder.Services.AddSingleton(new ToolRegistry());

builder.Services.AddSingleton<RunQueue>();
builder.Services.AddSingleton<RunBroadcaster>();
builder.Services.AddSingleton<RunService>();
builder.Services.AddHostedService<RunWorker>();
builder.Services.AddScoped<WorkflowStore>();

builder.Services.AddControllers()
    // Serialise enums as names. A stored workflow and an API response are both things a
    // person reads, and "OnFailure" survives a schema change in a way that "1" does not.
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo
    {
        Title = "Conduit API",
        Version = "v1",
        Description =
            "Workflow orchestration for forensic command-line tooling. The UI in this application is one "
            + "client of this API; nothing in it uses a private channel."
    });

    var xml = Path.Combine(AppContext.BaseDirectory, "Conduit.Server.xml");
    if (File.Exists(xml))
    {
        options.IncludeXmlComments(xml);
    }
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseSerilogRequestLogging();
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
// Only redirect in non-development. Locally the app is reached over http, and in a
// real deployment TLS is terminated at the reverse proxy in front of it.
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseAntiforgery();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Conduit API v1");
    options.RoutePrefix = "api-docs";
    options.DocumentTitle = "Conduit API";
});

app.MapStaticAssets();
app.MapControllers();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

// Migrate and seed before serving: a first run against an empty file should land on a
// working application rather than an error page.
await SeedData.EnsureSeededAsync(app.Services);

app.Run();

/// <summary>Exposed so an integration test host can reference this assembly's entry point.</summary>
public partial class Program;
