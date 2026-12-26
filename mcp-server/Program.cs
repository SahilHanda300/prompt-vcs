using System.Text.RegularExpressions;
using Microsoft.Extensions.FileProviders;
using PromptVcs.Core;
using PromptVcs.McpServer.Hubs;
using PromptVcs.McpServer.Services;
using PromptVcs.McpServer.Tools;

const string DefaultPort = "5279";
var port = Environment.GetEnvironmentVariable("PROMPTVCS_MCP_PORT") ?? DefaultPort;

var builder = WebApplication.CreateBuilder(args);
// Loopback only: PromptVCS runs on this machine and is not exposed to the network.
builder.WebHost.UseUrls($"http://localhost:{port}");

// ClientTimeoutInterval/KeepAliveInterval raised past SignalR's 30s
// defaults to match the Runner's own HubConnectionBuilder settings and
// RunnerDispatchInvoker's 5-minute application-level job timeout — both
// sides of a SignalR connection enforce their own timeout independently,
// so raising only the client's would still leave the server free to drop
// the connection first. See PromptVcs.Runner/Program.cs for the matching
// client-side config and why this was needed (a long opus/attachment
// generation call was reliably triggering "Connection closed with an
// error" once calls started regularly running past ~30s).
builder.Services.AddSignalR(options =>
{
    options.ClientTimeoutInterval = TimeSpan.FromMinutes(6);
    options.KeepAliveInterval = TimeSpan.FromSeconds(15);
});

var sqlConnectionString = Environment.GetEnvironmentVariable("PROMPTVCS_SQL_CONNECTION")
    ?? builder.Configuration.GetConnectionString("PromptVcs")
    ?? throw new InvalidOperationException("No SQL Server connection string configured.");
builder.Services.AddSingleton(_ => new SqlDatabase(sqlConnectionString));
builder.Services.AddSingleton<IServerStore, ServerStore>();
builder.Services.AddSingleton<RunnerRegistry>();
builder.Services.AddSingleton<BuildProgressTracker>();
builder.Services.AddSingleton<RunnerDispatchInvoker>();
builder.Services.AddSingleton<IClaudeCodeInvoker>(sp => sp.GetRequiredService<RunnerDispatchInvoker>());

// Core pipeline — each stage depends only on the abstractions it needs
// (IClaudeCodeInvoker, IPromptValidator, IGenerationPromptBuilder,
// IArtifactSanitizer, IArtifactWriter), not on each other's concrete types.
builder.Services.AddSingleton<IPromptValidator, PromptValidator>();
builder.Services.AddSingleton<IGenerationPromptBuilder, GenerationPromptBuilder>();
builder.Services.AddSingleton<IArtifactSanitizer, ArtifactSanitizer>();
builder.Services.AddSingleton<IArtifactWriter>(_ => new ArtifactWriter(Path.Combine(builder.Environment.ContentRootPath, "site")));
builder.Services.AddSingleton<IQaService, Qa>();
builder.Services.AddSingleton<IPublishService, PublishRules>();
builder.Services.AddSingleton<IPipelineService, Pipeline>();
builder.Services.AddSingleton<IPromptService, PromptService>();
builder.Services.AddSingleton<ILiveContentService, LiveContentService>();

// Auth — AuthService composes these four single-purpose collaborators
// instead of doing hashing + password-policy + user storage + session
// storage all in one class.
builder.Services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
builder.Services.AddSingleton<IPasswordPolicy, PasswordPolicy>();
builder.Services.AddSingleton<IUserRepository, SqlUserRepository>();
builder.Services.AddSingleton<ISessionRepository, SqlSessionRepository>();
builder.Services.AddSingleton<IAuthService, AuthService>();

// The CLI behind /terminal. The project reference builds it alongside the
// server, into the matching bin/<configuration>/<framework> folder.
var outputSubPath = Path.GetRelativePath(Path.Combine(AppContext.BaseDirectory, "../.."), AppContext.BaseDirectory);
var cliDllPath = Environment.GetEnvironmentVariable("PROMPTVCS_CLI_PATH")
    ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../PromptVcs.Cli/bin", outputSubPath, "prompt-vcs.dll"));
builder.Services.AddSingleton(_ => new TerminalSessionManager(cliDllPath, int.Parse(port)));

builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .WithTools<PromptTools>()
    .WithTools<AuthTools>();

var app = builder.Build();

// Fail at startup, not on the first request, if SQL Server can't be reached.
await app.Services.GetRequiredService<SqlDatabase>().InitializeAsync();

app.UseWebSockets();
app.UseStaticFiles(); // default wwwroot — serves wwwroot/terminal.html at /terminal.html

var siteDir = Path.Combine(app.Environment.ContentRootPath, "site");
Directory.CreateDirectory(siteDir);

// Every site's root gets re-rendered through Claude Code on each visit
// instead of being served as the static snapshot taken at generation time
// — see ILiveContentService. Only the root alias (/site/{id} or
// /site/{id}/) is dynamic; a specific /site/{id}/v{n}/ build stays an
// immutable historical artifact, same as before. Placed ahead of
// UseStaticFiles so it can intercept before the static file server would
// otherwise just serve the on-disk index.html.
var sitePattern = new Regex(@"^/site/([^/]+)/?$", RegexOptions.Compiled);
app.Use(async (context, next) =>
{
    var match = sitePattern.Match(context.Request.Path.Value ?? "");
    if (!match.Success)
    {
        await next(context);
        return;
    }

    var promptId = match.Groups[1].Value;
    var store = context.RequestServices.GetRequiredService<IServerStore>();
    var record = await store.ReadAsync(s => s.Prompts.GetValueOrDefault(promptId));
    if (record == null)
    {
        await next(context);
        return;
    }

    var writer = context.RequestServices.GetRequiredService<IArtifactWriter>();
    var cachedHtml = await writer.ReadLatestAsync(promptId);
    if (cachedHtml == null)
    {
        await next(context);
        return;
    }

    var originalContent = record.History.LastOrDefault()?.Content ?? "";
    var live = context.RequestServices.GetRequiredService<ILiveContentService>();
    var freshHtml = await live.GetFreshHtmlAsync(record, originalContent, cachedHtml, context.RequestAborted);

    context.Response.ContentType = "text/html; charset=utf-8";
    await context.Response.WriteAsync(freshHtml ?? cachedHtml, context.RequestAborted);
});

app.UseDefaultFiles(new DefaultFilesOptions
{
    FileProvider = new PhysicalFileProvider(siteDir),
    RequestPath = "/site",
});
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(siteDir),
    RequestPath = "/site",
    OnPrepareResponse = ctx =>
    {
        if (ctx.File.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.ContentType = "text/html; charset=utf-8";
        }
    },
});

app.MapGet("/", () => "PromptVCS MCP server is running. MCP endpoint: /mcp, runner hub: /runnerhub, artifacts: /site/<promptId>/, terminal: /terminal");
app.MapGet("/terminal", () => Results.Redirect("/terminal.html"));

// The terminal page's "Web App" link, so it follows the web app's port.
var webUrl = $"http://localhost:{Environment.GetEnvironmentVariable("PROMPTVCS_WEB_PORT") ?? "3000"}";
app.MapGet("/web", () => Results.Redirect(webUrl));

// Downloads the last generated build's HTML source as a file — the static
// on-disk snapshot (same one a /site/{id}/v{n}/ link serves), not a fresh
// live-rendered copy: a download should be an instant, predictable file,
// not something that spends a Claude Code call and varies between clicks.
app.MapGet("/site/{id}/download", async (string id, IServerStore store, IArtifactWriter writer) =>
{
    var record = await store.ReadAsync(s => s.Prompts.GetValueOrDefault(id));
    if (record == null) return Results.NotFound();

    var html = await writer.ReadLatestAsync(id);
    if (html == null) return Results.NotFound();

    return Results.File(System.Text.Encoding.UTF8.GetBytes(html), "text/html", $"{record.Name}.html");
});

// CLI-facing auth on /mcp is now per-user, via SQL Server-backed login (see
// AuthTools/AuthService) rather than a single shared token: every tool
// except login/register validates a sessionToken argument itself. There is
// deliberately no blanket gate in front of /mcp anymore — login/register
// have to be reachable before a caller has any session to present.
app.MapMcp("/mcp");
app.MapHub<RunnerHub>("/runnerhub");

app.Map("/terminal-ws", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    // No token gate here anymore — the spawned CLI's own register/login
    // (SQL Server-backed) is the real gate now, same as /mcp. Anyone can open a
    // terminal session, but they can't do anything beyond register/login
    // without real credentials.
    var terminalSessions = context.RequestServices.GetRequiredService<TerminalSessionManager>();
    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    await terminalSessions.RunSessionAsync(socket, context.RequestAborted);
});

app.Lifetime.ApplicationStarted.Register(() =>
{
    var previous = Console.ForegroundColor;
    Console.ForegroundColor = ConsoleColor.Green;
    Console.WriteLine("PromptVCS MCP Server Live!");
    Console.ForegroundColor = previous;
    var publicUrl = $"http://localhost:{port}";
    Console.WriteLine($"  MCP endpoint: {publicUrl}/mcp");
    Console.WriteLine($"  Runner hub:   {publicUrl}/runnerhub");
    Console.WriteLine($"  Artifacts:    {publicUrl}/site/<promptId>/");
    Console.WriteLine($"  Terminal:     {publicUrl}/terminal");
});

app.Run();
