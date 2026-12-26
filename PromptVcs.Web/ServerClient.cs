using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace PromptVcs.Web;

/// <summary>
/// Thrown specifically when the MCP server responds with a structured
/// <c>"status":"error"</c> envelope — a real answer from the server, as
/// opposed to failing to reach it, a timeout, or an unparseable response
/// (all still plain <see cref="InvalidOperationException"/>, see
/// ServerClient.CallAsync). For a whoAmI call, this is the only way the
/// server can fail, so it reliably means "this session token is no longer
/// valid" — Program.cs's OnValidatePrincipal relies on that distinction to
/// avoid signing an admin out over a transient network/infra hiccup during
/// background revalidation (which previously looked identical to a
/// genuinely dead session, and silently broke the very request that
/// triggered it — antiforgery tokens are bound to the signed-in username,
/// so a mid-request sign-out made that request's own token "belong" to
/// nobody, failing with a bare 400).
/// </summary>
public class McpServerErrorException : InvalidOperationException
{
    public McpServerErrorException(string message) : base(message) { }
}

/// <summary>
/// The web app's only connection to the outside world: a real MCP client
/// calling the server's login/register/logout and create/edit/list/show/diff
/// tools — same tool surface PromptVcs.Cli uses, mirrored here rather than
/// shared, per the thin-client architecture decision. Unlike the CLI (which
/// caches its session token in a local file, since it's a single-user
/// process), a browser session belongs to one HTTP request/response cycle at
/// a time, so every call here takes the caller's sessionToken explicitly —
/// callers (page models) source it from the signed-in cookie's claims.
/// </summary>
public class ServerClient
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static string McpUrl() => Environment.GetEnvironmentVariable("PROMPTVCS_MCP_URL") ?? "http://localhost:5279/mcp";

    /// <summary>The browser terminal, served by the same server as /mcp.</summary>
    public static string CliUrl() => new Uri(new Uri(McpUrl()), "/terminal").ToString();

    /// Base URL for resolving the server's relative artifact links
    /// (e.g. "/site/<promptId>/") into absolute ones — needed because this
    /// app listens on its own port, not the MCP server's.
    public static string SiteBaseUrl()
    {
        var url = McpUrl();
        return url.EndsWith("/mcp", StringComparison.OrdinalIgnoreCase) ? url[..^4] : url;
    }

    public Task<AuthResultDto> LoginAsync(string username, string password) =>
        CallAsync<AuthResultDto>("login", new Dictionary<string, object?> { ["username"] = username, ["password"] = password });

    public Task<AuthResultDto> RegisterAsync(string username, string password) =>
        CallAsync<AuthResultDto>("register", new Dictionary<string, object?> { ["username"] = username, ["password"] = password });

    public Task<LogoutResultDto> LogoutAsync(string sessionToken) =>
        CallAsync<LogoutResultDto>("logout", new Dictionary<string, object?> { ["sessionToken"] = sessionToken });

    public Task<ChangePasswordResultDto> ChangePasswordAsync(string currentPassword, string newPassword, string sessionToken) =>
        CallAsync<ChangePasswordResultDto>("changePassword", new Dictionary<string, object?>
        {
            ["currentPassword"] = currentPassword,
            ["newPassword"] = newPassword,
            ["sessionToken"] = sessionToken,
        });

    public Task<ChangeUsernameResultDto> ChangeUsernameAsync(string currentPassword, string newUsername, string sessionToken) =>
        CallAsync<ChangeUsernameResultDto>("changeUsername", new Dictionary<string, object?>
        {
            ["currentPassword"] = currentPassword,
            ["newUsername"] = newUsername,
            ["sessionToken"] = sessionToken,
        });

    public Task<WhoAmIResultDto> WhoAmIAsync(string sessionToken) =>
        CallAsync<WhoAmIResultDto>("whoAmI", new Dictionary<string, object?> { ["sessionToken"] = sessionToken });

    public Task<List<UserSummaryDto>> ListUsersAsync(string sessionToken) =>
        CallAsync<List<UserSummaryDto>>("listUsers", new Dictionary<string, object?> { ["sessionToken"] = sessionToken });

    public Task<ResetResultDto> ResetAsync(string sessionToken) =>
        CallAsync<ResetResultDto>("reset", new Dictionary<string, object?> { ["sessionToken"] = sessionToken });

    public Task<CreateUserResultDto> CreateUserAsync(string username, string password, bool isAdmin, string sessionToken) =>
        CallAsync<CreateUserResultDto>("createUser", new Dictionary<string, object?>
        {
            ["username"] = username,
            ["password"] = password,
            ["isAdmin"] = isAdmin,
            ["sessionToken"] = sessionToken,
        });

    public Task<UpdateUserResultDto> UpdateUserAsync(string targetUsername, string? newUsername, string? newPassword, bool? isAdmin, string sessionToken) =>
        CallAsync<UpdateUserResultDto>("updateUser", new Dictionary<string, object?>
        {
            ["targetUsername"] = targetUsername,
            ["newUsername"] = newUsername,
            ["newPassword"] = newPassword,
            ["isAdmin"] = isAdmin,
            ["sessionToken"] = sessionToken,
        });

    public Task<DeleteUserResultDto> DeleteUserAsync(string targetUsername, string sessionToken) =>
        CallAsync<DeleteUserResultDto>("deleteUser", new Dictionary<string, object?> { ["targetUsername"] = targetUsername, ["sessionToken"] = sessionToken });

    public Task<DeletePromptResultDto> DeletePromptAsync(string name, string sessionToken) =>
        CallAsync<DeletePromptResultDto>("deletePrompt", new Dictionary<string, object?> { ["name"] = name, ["sessionToken"] = sessionToken });

    public Task<RenamePromptResultDto> RenamePromptAsync(string name, string newName, string sessionToken) =>
        CallAsync<RenamePromptResultDto>("renamePrompt", new Dictionary<string, object?> { ["name"] = name, ["newName"] = newName, ["sessionToken"] = sessionToken });

    public Task<ToggleFavoriteResultDto> ToggleFavoriteAsync(string name, string sessionToken) =>
        CallAsync<ToggleFavoriteResultDto>("toggleFavorite", new Dictionary<string, object?> { ["name"] = name, ["sessionToken"] = sessionToken });

    public Task<PipelineResultDto> CreateAsync(string name, string content, List<AttachmentDto>? attachments, string sessionToken) =>
        CallAsync<PipelineResultDto>("create", new Dictionary<string, object?>
        {
            ["name"] = name,
            ["content"] = content,
            ["attachments"] = ToArgs(attachments),
            ["sessionToken"] = sessionToken,
        });

    public Task<PipelineResultDto> EditAsync(string name, string content, List<AttachmentDto>? attachments, string sessionToken) =>
        CallAsync<PipelineResultDto>("edit", new Dictionary<string, object?>
        {
            ["name"] = name,
            ["content"] = content,
            ["attachments"] = ToArgs(attachments),
            ["sessionToken"] = sessionToken,
        });

    public Task<PipelineResultDto> RollbackAsync(string name, int? version, string sessionToken) =>
        CallAsync<PipelineResultDto>("rollback", new Dictionary<string, object?> { ["name"] = name, ["version"] = version, ["sessionToken"] = sessionToken });

    // Nested plain dictionaries, not typed DTOs — guarantees the exact
    // "fileName"/"contentType"/"base64Data" keys the server's tool
    // expects regardless of whatever JSON naming policy the MCP client
    // library applies to the outer argument dictionary's values.
    private static List<Dictionary<string, object?>>? ToArgs(List<AttachmentDto>? attachments) =>
        attachments?.Select(a => new Dictionary<string, object?>
        {
            ["fileName"] = a.FileName,
            ["contentType"] = a.ContentType,
            ["base64Data"] = a.Base64Data,
        }).ToList();

    public Task<ProgressResultDto> ProgressAsync(string name, string sessionToken) =>
        CallAsync<ProgressResultDto>("progress", new Dictionary<string, object?> { ["name"] = name, ["sessionToken"] = sessionToken });

    public Task<List<PromptListItemDto>> ListAsync(string sessionToken) =>
        CallAsync<List<PromptListItemDto>>("list", new Dictionary<string, object?> { ["sessionToken"] = sessionToken });

    public Task<ShowResultDto> ShowAsync(string name, int? version, string sessionToken) =>
        CallAsync<ShowResultDto>("show", new Dictionary<string, object?> { ["name"] = name, ["version"] = version, ["sessionToken"] = sessionToken });

    public Task<PromptDiffResultDto> DiffAsync(string name, int v1, int v2, string sessionToken) =>
        CallAsync<PromptDiffResultDto>("diff", new Dictionary<string, object?> { ["name"] = name, ["v1"] = v1, ["v2"] = v2, ["sessionToken"] = sessionToken });

    private static async Task<T> CallAsync<T>(string toolName, Dictionary<string, object?> arguments)
    {
        var options = new HttpClientTransportOptions { Endpoint = new Uri(McpUrl()) };
        var transport = new HttpClientTransport(options);

        McpClient client;
        try
        {
            client = await McpClient.CreateAsync(transport);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"MCP server not reachable at {McpUrl()}: {ex.Message}");
        }

        await using (client)
        {
            CallToolResult result;
            try
            {
                result = await client.CallToolAsync(toolName, arguments!);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Call to \"{toolName}\" failed: {ex.Message}");
            }

            var text = result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text;
            if (text == null)
            {
                throw new InvalidOperationException($"\"{toolName}\" returned no content.");
            }
            if (result.IsError == true)
            {
                throw new InvalidOperationException($"\"{toolName}\" failed: {text}");
            }

            JsonElement envelope;
            try
            {
                envelope = JsonSerializer.Deserialize<JsonElement>(text, JsonOptions);
            }
            catch (JsonException)
            {
                throw new InvalidOperationException($"\"{toolName}\" returned unparseable response: {text}");
            }

            var status = envelope.TryGetProperty("status", out var statusProp) ? statusProp.GetString() : null;
            if (status == "error")
            {
                var message = envelope.TryGetProperty("message", out var msgProp) ? msgProp.GetString() : "Unknown server error.";
                throw new McpServerErrorException(message ?? "Unknown server error.");
            }

            if (!envelope.TryGetProperty("data", out var dataProp))
            {
                throw new InvalidOperationException($"\"{toolName}\" response missing \"data\".");
            }

            var data = dataProp.Deserialize<T>(JsonOptions);
            if (data == null)
            {
                throw new InvalidOperationException($"\"{toolName}\" returned null data.");
            }
            return data;
        }
    }
}
