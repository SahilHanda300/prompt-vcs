using System.Net.Http;
using System.Text;
using PromptVcs.Cli;

Console.OutputEncoding = Encoding.UTF8;
// Force CRLF regardless of OS default (bare LF on Linux). Real terminals get
// LF-to-CRLF translated for free by the TTY driver; this CLI's output can
// also be piped through a non-TTY bridge (the web terminal), which performs
// no such translation — without it, xterm.js moves down a row on each "\n"
// without returning to column 0, staircasing every line to the right.
Console.Out.NewLine = "\r\n";

var client = new ServerClient();
var webAppUrl = $"http://localhost:{Environment.GetEnvironmentVariable("PROMPTVCS_WEB_PORT") ?? "3000"}";

var commandUsage = new Dictionary<string, string>
{
    // "register"/"login" are deliberately not listed here (or in help/the
    // welcome banner) — they're still fully functional commands, but the
    // /terminal page's own login form now sends them on the user's behalf,
    // so they're an implementation detail rather than something to
    // advertise for manual typing.
    ["logout"] = "logout",
    ["passwd"] = "passwd <currentPassword> <newPassword>",
    ["rename"] = "rename <newUsername> <currentPassword>",
    ["create"] = "create <name> [prompt text | --file <path>]",
    ["edit"] = "edit <name> [prompt text | --file <path>]",
    ["rollback"] = "rollback <name> [version]",
    ["delete"] = "delete <name>",
    ["renameprompt"] = "renameprompt <name> <newName>",
    ["favorite"] = "favorite <name>",
    ["list"] = "list",
    ["show"] = "show <name> [version]",
    ["diff"] = "diff <name> [v1] [v2]",
    ["download"] = "download <name> [path]",
    ["reset"] = "reset",
    ["whoami"] = "whoami",
    ["users"] = "users",
    ["adduser"] = "adduser <username> <password> [--admin]",
    ["updateuser"] = "updateuser <username> [--username <new>] [--password <new>] [--admin true|false]",
    ["deleteuser"] = "deleteuser <username>",
};
var isInteractive = false;

// Short aliases so everyday commands stay quick to type.
var aliases = new Dictionary<string, string>
{
    ["new"] = "create", ["add"] = "create",
    ["ls"] = "list", ["l"] = "list",
    ["rm"] = "delete", ["del"] = "delete",
    ["rb"] = "rollback", ["undo"] = "rollback",
    ["fav"] = "favorite", ["star"] = "favorite",
    ["mv"] = "renameprompt",
    ["dl"] = "download", ["get"] = "download",
    ["who"] = "whoami",
    ["cat"] = "show", ["view"] = "show",
    ["e"] = "edit",
    ["?"] = "help",
    ["clear"] = "cls",
};

if (args.Length == 0)
{
    isInteractive = true;
    return await RunInteractiveAsync();
}

return await RunCommandAsync(args);

async Task<int> RunInteractiveAsync()
{
    PrintWelcome();
    while (true)
    {
        WriteColor("prompt-vcs", ConsoleColor.Cyan);
        WriteColor(" ❯ ", ConsoleColor.Yellow);
        var line = Console.ReadLine();
        if (line == null) return 0; // EOF (e.g. redirected/closed input)

        line = line.Trim();
        if (line.Length == 0) continue;
        if (line is "exit" or "quit") return 0;

        await RunCommandAsync(Tokenize(line));
    }
}

void PrintWelcome()
{
    WriteLineColor("╭──────────────────────────────────────╮", ConsoleColor.Cyan);
    WriteLineColor("│  PromptVCS · version control for     │", ConsoleColor.Cyan);
    WriteLineColor("│  prompts: dev → qa → prod pipeline   │", ConsoleColor.Cyan);
    WriteLineColor("╰──────────────────────────────────────╯", ConsoleColor.Cyan);
    var who = SessionCache.Load();
    if (who != null)
    {
        Console.Write("Signed in as ");
        WriteColor(who.Username + (who.IsAdmin ? " (admin)" : ""), ConsoleColor.Green);
        Console.WriteLine();
    }
    Console.Write("Try ");
    WriteColor("ls", ConsoleColor.Yellow);
    Console.Write(", ");
    WriteColor("new <name> <prompt>", ConsoleColor.Yellow);
    Console.Write(", ");
    WriteColor("help", ConsoleColor.Yellow);
    Console.Write(", or ");
    WriteColor("exit", ConsoleColor.Yellow);
    Console.WriteLine(".");
    PrintWebAppLink();
    Console.WriteLine();
}

async Task<int> RunCommandAsync(string[] cmdArgs)
{
    var command = aliases.TryGetValue(cmdArgs[0], out var aliased) ? aliased : cmdArgs[0];
    try
    {
        switch (command)
        {
            case "cls":
                Console.Write("\x1b[2J\x1b[H");
                break;
            case "register":
                await RunRegisterAsync(RequireArg(cmdArgs, 1, "username"), RequireArg(cmdArgs, 2, "password"));
                break;
            case "login":
                await RunLoginAsync(RequireArg(cmdArgs, 1, "username"), RequireArg(cmdArgs, 2, "password"));
                break;
            case "logout":
                await RunLogoutAsync();
                break;
            case "passwd":
                await RunPasswdAsync(RequireArg(cmdArgs, 1, "currentPassword"), RequireArg(cmdArgs, 2, "newPassword"));
                break;
            case "rename":
                await RunRenameAsync(RequireArg(cmdArgs, 1, "newUsername"), RequireArg(cmdArgs, 2, "currentPassword"));
                break;
            case "create":
                await RunCreateAsync(RequireArg(cmdArgs, 1, "name"), ReadContent(cmdArgs, isInteractive));
                break;
            case "edit":
                await RunEditAsync(RequireArg(cmdArgs, 1, "name"), ReadContent(cmdArgs, isInteractive));
                break;
            case "rollback":
                await RunRollbackAsync(RequireArg(cmdArgs, 1, "name"), ParseVersionArg(cmdArgs, 2, "--version", "-v"));
                break;
            case "delete":
                await RunDeleteAsync(RequireArg(cmdArgs, 1, "name"));
                break;
            case "renameprompt":
                await RunRenamePromptAsync(RequireArg(cmdArgs, 1, "name"), RequireArg(cmdArgs, 2, "newName"));
                break;
            case "favorite":
                await RunFavoriteAsync(RequireArg(cmdArgs, 1, "name"));
                break;
            case "list":
                await RunListAsync();
                break;
            case "show":
                await RunShowAsync(RequireArg(cmdArgs, 1, "name"), ParseVersionArg(cmdArgs, 2, "--version", "-v"));
                break;
            case "diff":
                await RunDiffAsync(RequireArg(cmdArgs, 1, "name"), cmdArgs.Length > 2 ? ParseVersionToken(cmdArgs[2]) : null, cmdArgs.Length > 3 ? ParseVersionToken(cmdArgs[3]) : null);
                break;
            case "download":
                await RunDownloadAsync(RequireArg(cmdArgs, 1, "name"), GetOption(cmdArgs, "--output", "-o") ?? (cmdArgs.Length > 2 && !cmdArgs[2].StartsWith('-') ? cmdArgs[2] : null));
                break;
            case "reset":
                await RunResetAsync();
                break;
            case "whoami":
                await RunWhoAmIAsync();
                break;
            case "users":
                await RunUsersAsync();
                break;
            case "adduser":
                await RunAddUserAsync(RequireArg(cmdArgs, 1, "username"), RequireArg(cmdArgs, 2, "password"), HasFlag(cmdArgs, "--admin"));
                break;
            case "updateuser":
                await RunUpdateUserAsync(RequireArg(cmdArgs, 1, "username"), GetOption(cmdArgs, "--username", "-u"), GetOption(cmdArgs, "--password", "-p"), ParseBoolOption(cmdArgs, "--admin", "-a"));
                break;
            case "deleteuser":
                await RunDeleteUserAsync(RequireArg(cmdArgs, 1, "username"));
                break;
            case "-h":
            case "--help":
            case "help":
                PrintUsage();
                break;
            default:
                WriteLineColor($"✗ Unknown command: {command}", ConsoleColor.Red);
                var suggestion = SuggestCommand(command, commandUsage.Keys.Concat(aliases.Keys));
                if (suggestion != null)
                {
                    Console.Write("Did you mean ");
                    WriteColor(suggestion, ConsoleColor.Yellow);
                    Console.WriteLine("?");
                    var suggestedKey = aliases.TryGetValue(suggestion, out var target) ? target : suggestion;
                    if (commandUsage.TryGetValue(suggestedKey, out var suggestedUsage))
                    {
                        WriteLineColor($"  Usage: {suggestedUsage}", ConsoleColor.Yellow);
                    }
                }
                else
                {
                    PrintUsage();
                }
                return 1;
        }
    }
    catch (CliUsageException ex)
    {
        // Only argument-shape problems (missing name, no content, etc.) get
        // the usage hint — it would be misleading noise on domain errors
        // like "prompt already exists", which already say what to do instead.
        WriteLineColor($"✗ {ex.Message}", ConsoleColor.Red);
        if (commandUsage.TryGetValue(command, out var usage))
        {
            WriteLineColor($"  Usage: {usage}", ConsoleColor.Yellow);
        }
        return 1;
    }
    catch (Exception ex)
    {
        WriteLineColor($"✗ {ex.Message}", ConsoleColor.Red);
        return 1;
    }

    return 0;
}

/// Finds the closest known command to a mistyped one (e.g. "int" -> "init"),
/// so a typo gets a helpful hint instead of just "unknown command".
static string? SuggestCommand(string input, IEnumerable<string> knownCommands)
{
    string? best = null;
    var bestDistance = int.MaxValue;
    foreach (var candidate in knownCommands)
    {
        var distance = LevenshteinDistance(input, candidate);
        if (distance < bestDistance)
        {
            bestDistance = distance;
            best = candidate;
        }
    }
    return bestDistance <= 2 ? best : null;
}

static int LevenshteinDistance(string a, string b)
{
    var d = new int[a.Length + 1, b.Length + 1];
    for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
    for (var j = 0; j <= b.Length; j++) d[0, j] = j;

    for (var i = 1; i <= a.Length; i++)
    {
        for (var j = 1; j <= b.Length; j++)
        {
            var cost = a[i - 1] == b[j - 1] ? 0 : 1;
            d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
        }
    }
    return d[a.Length, b.Length];
}

async Task RunRegisterAsync(string username, string password)
{
    var cached = SessionCache.Load();
    var result = await client.RegisterAsync(username, password);
    WriteLineColor($"Registered {username}{(result.IsAdmin ? " (admin)" : "")}.", ConsoleColor.Green);

    // Only auto-adopt the new session when there was no existing one — an
    // already-logged-in user registering someone else (e.g. from the same
    // terminal) should stay logged in as themselves, not get silently
    // switched to the new account.
    if (cached == null)
    {
        SessionCache.Save(new CachedSession(result.SessionToken!, username, result.IsAdmin));
        WriteLineColor($"Logged in as {username}.", ConsoleColor.Green);
    }
}

async Task RunLoginAsync(string username, string password)
{
    var result = await client.LoginAsync(username, password);
    SessionCache.Save(new CachedSession(result.SessionToken!, username, result.IsAdmin));
    WriteLineColor($"Logged in as {username}{(result.IsAdmin ? " (admin)" : "")}.", ConsoleColor.Green);
}

async Task RunLogoutAsync()
{
    var cached = SessionCache.Load();
    if (cached == null)
    {
        WriteLineColor("Not logged in.", ConsoleColor.Yellow);
        return;
    }
    await client.LogoutAsync(cached.SessionToken);
    SessionCache.Clear();
    WriteLineColor("Logged out.", ConsoleColor.Green);
}

async Task RunPasswdAsync(string currentPassword, string newPassword)
{
    await client.ChangePasswordAsync(currentPassword, newPassword);
    WriteLineColor("Password changed.", ConsoleColor.Green);
}

async Task RunRenameAsync(string newUsername, string currentPassword)
{
    var result = await client.ChangeUsernameAsync(currentPassword, newUsername);
    // Session token and admin status are unaffected by a rename — only the
    // cached username needs updating, same as the web app re-issuing its
    // auth cookie's username claim after a successful change.
    var cached = SessionCache.Load();
    if (cached != null)
    {
        SessionCache.Save(cached with { Username = result.Username });
    }
    WriteLineColor($"Username changed to {result.Username}.", ConsoleColor.Green);
}

async Task RunResetAsync()
{
    await client.ResetAsync();
    WriteLineColor("Store reset. All prompts and generated sites deleted.", ConsoleColor.Yellow);
}

async Task RunWhoAmIAsync()
{
    var result = await client.WhoAmIAsync();
    Console.WriteLine($"{result.Username}{(result.IsAdmin ? " (admin)" : "")}");
}

async Task RunUsersAsync()
{
    var users = await client.ListUsersAsync();
    Console.WriteLine(string.Join("\t", new[] { "username", "role" }));
    foreach (var u in users)
    {
        Console.WriteLine($"{u.Username}\t{(u.IsAdmin ? "admin" : "user")}");
    }
}

async Task RunAddUserAsync(string username, string password, bool isAdmin)
{
    await client.CreateUserAsync(username, password, isAdmin);
    WriteLineColor($"Created {username}{(isAdmin ? " (admin)" : "")}.", ConsoleColor.Green);
}

async Task RunUpdateUserAsync(string targetUsername, string? newUsername, string? newPassword, bool? isAdmin)
{
    var result = await client.UpdateUserAsync(targetUsername, newUsername, newPassword, isAdmin);
    WriteLineColor($"Updated {result.Username}.", ConsoleColor.Green);
}

async Task RunDeleteUserAsync(string targetUsername)
{
    await client.DeleteUserAsync(targetUsername);
    WriteLineColor($"Deleted user \"{targetUsername}\" and everything they owned.", ConsoleColor.Yellow);
}

async Task RunCreateAsync(string name, string content)
{
    WriteLineColor($"Creating \"{name}\" and running the pipeline…", ConsoleColor.Gray);
    var result = await client.CreateAsync(name, content);
    PrintPipelineResult(result);
}

async Task RunEditAsync(string name, string content)
{
    WriteLineColor($"Submitting a new version of \"{name}\"…", ConsoleColor.Gray);
    var result = await client.EditAsync(name, content);
    PrintPipelineResult(result);
}

async Task RunRollbackAsync(string name, int? version)
{
    // In the REPL with no version given, show the history and let the user
    // pick; one-shot calls keep the "previous version" default.
    if (version == null && isInteractive)
    {
        var info = await client.ShowAsync(name, null);
        var live = info.Record.Environments.Prod ?? info.Record.History.Last().Version;
        var candidates = info.Record.History.Where(h => h.Version != live).OrderByDescending(h => h.Version).ToList();
        if (candidates.Count == 0)
        {
            WriteLineColor("Nothing to roll back to — only one version exists.", ConsoleColor.Yellow);
            return;
        }
        var previous = candidates.Where(h => h.Version < live).Select(h => (int?)h.Version).DefaultIfEmpty(null).Max() ?? candidates[0].Version;
        WriteLineColor($"Versions of \"{name}\" (live: v{live})", ConsoleColor.Cyan);
        foreach (var h in candidates)
        {
            var flat = h.Content.Replace("\r", " ").Replace("\n", " ");
            var preview = flat.Length > 50 ? flat[..50] + "…" : flat;
            WriteColor($"  v{h.Version,-3}", ConsoleColor.Green);
            WriteLineColor($" {h.CreatedAt.ToLocalTime():MMM d HH:mm}  {preview}", ConsoleColor.Gray);
        }
        Console.Write($"Restore which version? [Enter = v{previous}, q = cancel] ");
        var answer = Console.ReadLine()?.Trim() ?? "";
        if (answer.Equals("q", StringComparison.OrdinalIgnoreCase))
        {
            WriteLineColor("Cancelled.", ConsoleColor.Yellow);
            return;
        }
        version = answer.Length == 0 ? previous : ParseVersionToken(answer);
    }

    WriteLineColor("Rolling back and running the pipeline…", ConsoleColor.Gray);
    PrintPipelineResult(await client.RollbackAsync(name, version));
}

async Task RunDeleteAsync(string name)
{
    await client.DeletePromptAsync(name);
    WriteLineColor($"Deleted \"{name}\".", ConsoleColor.Yellow);
}

async Task RunRenamePromptAsync(string name, string newName)
{
    var result = await client.RenamePromptAsync(name, newName);
    WriteLineColor($"Renamed \"{name}\" to \"{result.Name}\".", ConsoleColor.Green);
}

async Task RunFavoriteAsync(string name)
{
    var result = await client.ToggleFavoriteAsync(name);
    WriteLineColor(result.IsFavorite ? $"★ Favorited \"{name}\"." : $"☆ Unfavorited \"{name}\".", ConsoleColor.Green);
}

async Task RunListAsync()
{
    var items = await client.ListAsync();
    if (items.Count == 0)
    {
        Console.WriteLine("No prompts yet. Create one with: new <name> <prompt text>");
        return;
    }
    // "owner" only means something when the caller can see more than their
    // own prompts (i.e. an admin — see the server's ownership scoping) —
    // for a normal user every row is their own, so the column would just
    // repeat their own username uselessly.
    var showOwner = items.Any(r => r.Owner != null) && items.Select(r => r.Owner).Distinct().Count() > 1;
    var headers = showOwner
        ? new[] { "", "NAME", "OWNER", "DEV", "QA", "PROD", "LATEST BUILD" }
        : new[] { "", "NAME", "DEV", "QA", "PROD", "LATEST BUILD" };
    var rows = new List<(string Text, ConsoleColor? Color)[]>();
    foreach (var r in items.OrderByDescending(r => r.IsFavorite).ThenBy(r => r.Name))
    {
        var cells = new List<(string Text, ConsoleColor? Color)> { (r.IsFavorite ? "★" : " ", ConsoleColor.Yellow), (r.Name, null) };
        if (showOwner) cells.Add((r.Owner ?? "-", ConsoleColor.Gray));
        cells.Add((Env(r.Dev), null));
        cells.Add((Env(r.Qa), null));
        cells.Add((Env(r.Prod), null));
        cells.Add(r.LatestBuild != null
            ? ($"{BuildIcon(r.LatestBuild.Status)} {r.LatestBuild.Status} (v{r.LatestBuild.BuildVersion})", BuildStatusColor(r.LatestBuild.Status))
            : ("-", ConsoleColor.Gray));
        rows.Add(cells.ToArray());
    }
    PrintTable(headers, rows);
    WriteLineColor($"{items.Count} prompt{(items.Count == 1 ? "" : "s")}", ConsoleColor.Gray);
}

static string BuildIcon(string status) => status switch { "success" => "✓", "failed" => "✗", "skipped" => "•", _ => "…" };

static string Env(int? v) => v != null ? $"v{v}" : "-";

static void PrintTable(string[] headers, List<(string Text, ConsoleColor? Color)[]> rows)
{
    var widths = headers.Select((h, i) => Math.Max(h.Length, rows.Max(r => r[i].Text.Length))).ToArray();
    Console.Write("  ");
    for (var i = 0; i < headers.Length; i++) WriteColor(headers[i].PadRight(widths[i] + 2), ConsoleColor.Cyan);
    Console.WriteLine();
    WriteLineColor("  " + new string('─', widths.Sum() + 2 * widths.Length), ConsoleColor.Gray);
    foreach (var row in rows)
    {
        Console.Write("  ");
        for (var i = 0; i < row.Length; i++) WriteColor(row[i].Text.PadRight(widths[i] + 2), row[i].Color);
        Console.WriteLine();
    }
}

static ConsoleColor? BuildStatusColor(string status) => status switch
{
    "success" => ConsoleColor.Green,
    "failed" => ConsoleColor.Red,
    "skipped" => ConsoleColor.Yellow,
    _ => null,
};

async Task RunShowAsync(string name, int? version)
{
    var result = await client.ShowAsync(name, version);
    var record = result.Record;
    WriteColor(record.Name, ConsoleColor.Cyan);
    WriteLineColor($"  v{result.Version}", ConsoleColor.Yellow);
    WriteLineColor(new string('─', 40), ConsoleColor.Gray);
    Console.WriteLine(result.Content);
    WriteLineColor(new string('─', 40), ConsoleColor.Gray);
    Console.WriteLine($"Environments  dev {Env(record.Environments.Dev)}  ·  qa {Env(record.Environments.Qa)}  ·  prod {Env(record.Environments.Prod)}");
    Console.WriteLine($"Versions      {string.Join("  ", record.History.Select(h => "v" + h.Version))}");
    if (record.QaCheckpoints.Count > 0)
    {
        Console.WriteLine();
        WriteLineColor("QA", ConsoleColor.Cyan);
        foreach (var cp in record.QaCheckpoints)
        {
            Console.Write($"  v{cp.Version,-3} ");
            WriteColor(cp.Passed ? "✓ passed" : "✗ failed", cp.Passed ? ConsoleColor.Green : ConsoleColor.Red);
            WriteLineColor($"  {cp.Timestamp.ToLocalTime():MMM d, HH:mm}", ConsoleColor.Gray);
        }
    }
    if (record.Builds.Count > 0)
    {
        Console.WriteLine();
        WriteLineColor("Builds", ConsoleColor.Cyan);
        foreach (var b in record.Builds)
        {
            Console.Write($"  build v{b.BuildVersion} (prompt v{b.PromptVersion})  ");
            WriteColor($"{BuildIcon(b.Status)} {b.Status}", BuildStatusColor(b.Status));
            if (b.ArtifactUrl != null) WriteColor($"  {ResolveArtifactUrl(b.ArtifactUrl)}", ConsoleColor.Gray);
            Console.WriteLine();
        }
    }
}

async Task RunDownloadAsync(string name, string? outputPath)
{
    // Goes straight over HTTP to mcp-server's /site/{id}/download, not
    // through an MCP tool call — it's the same static, unauthenticated
    // artifact endpoint the web app's "Download code" link uses (artifacts
    // are already public at /site/{id}/, same trust model as viewing one).
    var result = await client.ShowAsync(name, null);
    var url = ResolveArtifactUrl($"/site/{result.Record.Id}/download");
    if (url == null)
    {
        throw new InvalidOperationException("Could not resolve a download URL.");
    }

    using var http = new HttpClient();
    using var response = await http.GetAsync(url);
    if (!response.IsSuccessStatusCode)
    {
        throw new InvalidOperationException($"Download failed: {(int)response.StatusCode} {response.ReasonPhrase}");
    }

    var bytes = await response.Content.ReadAsByteArrayAsync();
    var path = outputPath ?? $"{name}.html";
    await File.WriteAllBytesAsync(path, bytes);
    WriteLineColor($"✓ Saved to {Path.GetFullPath(path)}", ConsoleColor.Green);
}

async Task RunDiffAsync(string name, int? v1Arg, int? v2Arg)
{
    // Defaults: no versions = last two; one version = that one vs. the latest.
    var versions = (await client.ShowAsync(name, null)).Record.History.Select(h => h.Version).OrderBy(v => v).ToList();
    if (versions.Count < 2 && (v1Arg == null || v2Arg == null))
    {
        throw new InvalidOperationException($"\"{name}\" has only one version — nothing to compare.");
    }
    var v2 = v2Arg ?? versions[^1];
    var v1 = v1Arg ?? versions.Where(v => v < v2).DefaultIfEmpty(versions[0]).Max();
    var diff = await client.DiffAsync(name, v1, v2);

    PrintVersionSummary(diff.V1);
    PrintVersionSummary(diff.V2);
    Console.WriteLine();

    Console.WriteLine("Prompt text:");
    PrintDiffLines(diff.ContentDiff);

    if (diff.ArtifactDiff != null)
    {
        Console.WriteLine();
        Console.WriteLine("Generated code:");
        PrintDiffLines(diff.ArtifactDiff);
    }
    else
    {
        Console.WriteLine();
        WriteLineColor("(No generated-code diff — one or both versions never produced a successful build.)", ConsoleColor.Yellow);
    }
}

void PrintVersionSummary(VersionDiffInfoDto info)
{
    Console.Write($"v{info.Version} — {info.CreatedAt.ToLocalTime():MMM d, h:mm tt} — ");
    if (info.QaPassed == null)
    {
        Console.Write("no QA checkpoint");
    }
    else
    {
        WriteColor(info.QaPassed == true ? "QA passed" : "QA failed", info.QaPassed == true ? ConsoleColor.Green : ConsoleColor.Red);
    }
    Console.Write(" — ");
    if (info.BuildStatus == null)
    {
        Console.Write("no build");
    }
    else
    {
        WriteColor($"build {info.BuildStatus} (v{info.BuildVersion})", BuildStatusColor(info.BuildStatus));
    }
    Console.WriteLine();
}

void PrintDiffLines(List<DiffLineDto> lines)
{
    foreach (var line in lines)
    {
        var (prefix, color) = line.Type switch
        {
            "inserted" => ("+", (ConsoleColor?)ConsoleColor.Green),
            "deleted" => ("-", (ConsoleColor?)ConsoleColor.Red),
            _ => (" ", (ConsoleColor?)null),
        };
        WriteLineColor($"{prefix} {line.Text}", color);
    }
}

void PrintPipelineResult(PipelineResultDto result)
{
    var cp = result.Checkpoint;
    Console.WriteLine();

    if (cp.Passed)
    {
        Console.Write($"v{result.Version}  ");
        WriteLineColor("✓ QA passed", ConsoleColor.Green);
    }
    else
    {
        var (label, check) = FindFailedCheck(cp.Checks);
        Console.Write($"v{result.Version}  ");
        WriteColor("✗ QA failed", ConsoleColor.Red);
        Console.WriteLine($" — {label}:");
        if (check.Detail != null)
        {
            WriteLineColor($"  {check.Detail}", ConsoleColor.Red);
        }
    }

    switch (result.Stage)
    {
        case "publishSkipped":
            WriteLineColor($"⚠ {result.Message}", ConsoleColor.Yellow);
            break;
        case "publishFailed":
            WriteLineColor($"✗ {result.Message}", ConsoleColor.Red);
            break;
        case "published":
            WriteLineColor($"✓ Site deployed: {ResolveArtifactUrl(result.Build?.ArtifactUrl)}", ConsoleColor.Green);
            break;
        case "qaFailed":
            break; // already shown above, nothing more to add
    }
}

static (string Label, QaCheckResultDto Check) FindFailedCheck(QaChecksDto checks)
{
    if (!checks.Validation.Passed) return ("validation", checks.Validation);
    if (!checks.ContentSafety.Passed) return ("content safety", checks.ContentSafety);
    return ("trial generation", checks.TrialGeneration);
}

/// The server stores/returns artifact paths as relative (e.g. "/site/demo/")
/// rather than baking in its own externally-visible hostname/port — the CLI
/// already knows the base it used to reach the server, so it resolves the
/// clickable link itself at display time.
static string? ResolveArtifactUrl(string? path)
{
    if (path == null) return null;
    if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || path.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
    {
        return path;
    }
    var mcpUrl = Environment.GetEnvironmentVariable("PROMPTVCS_MCP_URL") ?? "http://localhost:5279/mcp";
    var baseUrl = mcpUrl.EndsWith("/mcp", StringComparison.OrdinalIgnoreCase) ? mcpUrl[..^4] : mcpUrl;
    return baseUrl.TrimEnd('/') + path;
}

// Raw ANSI SGR codes rather than Console.ForegroundColor: this CLI runs in
// three contexts now (a local Windows console, a local Linux console, and
// piped through a WebSocket to a browser-based xterm.js terminal), and
// .NET's Console color API may silently no-op when it detects stdout isn't
// a real attached terminal — exactly the case once output is redirected to
// be pumped elsewhere. Raw codes work identically in all three.
static void WriteColor(string text, ConsoleColor? color)
{
    if (color == null) { Console.Write(text); return; }
    Console.Write($"{AnsiCode(color.Value)}{text}\x1b[0m");
}

static void WriteLineColor(string text, ConsoleColor? color)
{
    if (color == null) { Console.WriteLine(text); return; }
    Console.WriteLine($"{AnsiCode(color.Value)}{text}\x1b[0m");
}

static string AnsiCode(ConsoleColor color) => color switch
{
    ConsoleColor.Green => "\x1b[32m",
    ConsoleColor.Red => "\x1b[31m",
    ConsoleColor.Yellow => "\x1b[33m",
    ConsoleColor.Cyan => "\x1b[36m",
    ConsoleColor.Magenta => "\x1b[35m",
    ConsoleColor.Gray => "\x1b[90m",
    _ => "",
};

static string RequireArg(string[] args, int index, string label)
{
    if (index >= args.Length || args[index].StartsWith('-'))
    {
        throw new CliUsageException($"Missing required argument: {label}");
    }
    return args[index];
}

static string ReadContent(string[] args, bool isInteractive)
{
    var content = GetOption(args, "--content", "-c");
    if (content != null) return content;

    var file = GetOption(args, "--file", "-f");
    if (file != null) return File.ReadAllText(file);

    // Bare words after the name are the prompt itself: `new todo A todo app`.
    var rest = args.Skip(2).ToArray();
    if (rest.Length > 0 && !rest.Any(a => a.StartsWith('-')))
    {
        return string.Join(" ", rest);
    }

    // Reading the rest of stdin only makes sense for one-shot invocation
    // (e.g. `echo "..." | pvcs create x`) — inside the REPL, stdin is the
    // same stream driving the command loop, so this would swallow every
    // command typed afterward instead of just failing clearly.
    if (!isInteractive && Console.IsInputRedirected)
    {
        return Console.In.ReadToEnd();
    }

    if (isInteractive)
    {
        WriteColor("Prompt: ", ConsoleColor.Cyan);
        var typed = Console.ReadLine()?.Trim();
        if (!string.IsNullOrEmpty(typed)) return typed;
    }

    throw new CliUsageException("No prompt text given.");
}

static string? GetOption(string[] args, string longName, string shortName)
{
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (args[i] == longName || args[i] == shortName) return args[i + 1];
    }
    return null;
}

/// "3" and "v3" both mean version 3.
static int ParseVersionToken(string token)
{
    if (!int.TryParse(token.TrimStart('v', 'V'), out var n)) throw new CliUsageException($"Not a version number: {token}");
    return n;
}

/// Version from --version/-v, or else a bare positional token at `index`.
static int? ParseVersionArg(string[] args, int index, string longName, string shortName)
{
    var opt = GetOption(args, longName, shortName);
    if (opt != null) return ParseVersionToken(opt);
    if (index < args.Length && !args[index].StartsWith('-')) return ParseVersionToken(args[index]);
    return null;
}

static bool? ParseBoolOption(string[] args, string longName, string shortName)
{
    var value = GetOption(args, longName, shortName);
    return value != null ? bool.Parse(value) : null;
}

static bool HasFlag(string[] args, string flag) => args.Contains(flag);

/// Splits a typed line into argv-style tokens, honoring "quoted spans" so
/// --content "Build a calculator" works when typed directly at the prompt.
static string[] Tokenize(string line)
{
    var tokens = new List<string>();
    var current = new StringBuilder();
    var inQuotes = false;
    var hasToken = false;

    foreach (var c in line)
    {
        if (c == '"')
        {
            inQuotes = !inQuotes;
            hasToken = true;
            continue;
        }
        if (char.IsWhiteSpace(c) && !inQuotes)
        {
            if (hasToken)
            {
                tokens.Add(current.ToString());
                current.Clear();
                hasToken = false;
            }
            continue;
        }
        current.Append(c);
        hasToken = true;
    }
    if (hasToken) tokens.Add(current.ToString());

    return tokens.ToArray();
}

void PrintUsage()
{
    // Individual WriteLine/WriteLineColor calls, not one big raw-string
    // literal — a raw string's embedded newlines are baked into the string
    // itself and bypass Console.Out.NewLine entirely, reintroducing the same
    // bare-LF staircasing in the web terminal that the CRLF fix elsewhere
    // solved. One line for the command, one for its description — kept short
    // (not column-aligned to a shared width) on purpose: the browser
    // terminal is often narrower than a desktop console, and long aligned
    // lines wrap mid-word there since there's no reflow, just a fixed column
    // count.
    WriteLineColor("PromptVCS — version control for prompts", ConsoleColor.Cyan);

    PrintSection("Prompts");
    PrintCommand("new <name> <text>", "Create a prompt  (alias: create)");
    PrintCommand("edit <name> <text>", "Submit a new version  (alias: e)");
    PrintCommand("ls", "List prompts  (alias: list)");
    PrintCommand("show <name> [v]", "View a prompt or version  (alias: cat)");
    PrintCommand("diff <name> [v1] [v2]", "Compare versions (default: last two)");
    PrintCommand("rollback <name> [v]", "Restore a version as a new one  (alias: rb)");
    PrintCommand("dl <name> [path]", "Save the generated site as a file");
    PrintCommand("fav <name>", "Toggle the favorite star");
    PrintCommand("mv <name> <new>", "Rename a prompt");
    PrintCommand("rm <name>", "Delete a prompt");

    PrintSection("Account");
    PrintCommand("whoami", "Show current user  (alias: who)");
    PrintCommand("passwd <old> <new>", "Change your password");
    PrintCommand("rename <new> <pass>", "Change your username");
    PrintCommand("logout", "Sign out");

    PrintSection("Admin");
    PrintCommand("users", "List users");
    PrintCommand("adduser <u> <p> [--admin]", "Create a user");
    PrintCommand("updateuser <u> [options]", "Options: --username, --password, --admin");
    PrintCommand("deleteuser <u>", "Delete a user and their prompts");
    PrintCommand("reset", "Delete everything");

    Console.WriteLine();
    WriteLineColor("Tips: write versions as 3 or v3. Omit the text (e.g. `new todo`)", ConsoleColor.Gray);
    WriteLineColor("and you'll be prompted for it. `rollback <name>` lets you pick.", ConsoleColor.Gray);
    Console.WriteLine();
    PrintWebAppLink();
}

void PrintWebAppLink()
{
    Console.Write("Web app: ");
    WriteLineColor(webAppUrl, ConsoleColor.Cyan);
}

static void PrintSection(string title)
{
    Console.WriteLine();
    WriteLineColor(title.ToUpperInvariant(), ConsoleColor.Yellow);
}

static void PrintCommand(string usage, string description)
{
    WriteLineColor($"  {usage}", ConsoleColor.Green);
    WriteLineColor($"      {description}", ConsoleColor.Gray);
}

class CliUsageException(string message) : Exception(message);
