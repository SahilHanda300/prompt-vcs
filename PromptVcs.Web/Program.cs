using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using PromptVcs.Web;

// How often an already-signed-in cookie's role/username is re-checked
// against the live server, rather than trusted as-is until it expires.
// Exists because an admin action (demote/rename, see AdminUpdateUserAsync)
// takes effect in the database immediately, but a browser's cookie is an
// independent copy of that same information made at login time — without
// this, a just-demoted admin would keep seeing the "Admin" nav link and
// reaching /Admin for up to 30 days, until their cookie happened to expire.
var revalidationInterval = TimeSpan.FromSeconds(30);

const string DefaultPort = "3000";
var port = Environment.GetEnvironmentVariable("PROMPTVCS_WEB_PORT") ?? DefaultPort;

var builder = WebApplication.CreateBuilder(args);
// Loopback only: PromptVCS runs on this machine and is not exposed to the network.
builder.WebHost.UseUrls($"http://localhost:{port}");

builder.Services.AddSingleton<ServerClient>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "PromptVcsWebAuth";
        options.LoginPath = "/Login";
        // Matches AuthService.SessionLifetime server-side — the cookie
        // shouldn't outlive the session token it carries.
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = async context =>
        {
            var validatedAtRaw = context.Principal?.FindFirst(ClaimsPrincipalExtensions.ValidatedAtClaimType)?.Value;
            var token = context.Principal?.GetSessionToken();
            if (validatedAtRaw == null || token == null || !long.TryParse(validatedAtRaw, out var validatedAtSeconds))
            {
                // Cookie predates this claim (issued by an old build) or is
                // otherwise malformed — don't guess at its role, just make
                // the user log back in.
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            var validatedAt = DateTimeOffset.FromUnixTimeSeconds(validatedAtSeconds);
            if (DateTimeOffset.UtcNow - validatedAt < revalidationInterval)
            {
                return; // checked recently enough — trust the cookie as-is.
            }

            var client = context.HttpContext.RequestServices.GetRequiredService<ServerClient>();
            try
            {
                var who = await client.WhoAmIAsync(token);
                var identity = new ClaimsIdentity(
                    ClaimsPrincipalExtensions.BuildClaims(who.Username, token, who.IsAdmin),
                    CookieAuthenticationDefaults.AuthenticationScheme);
                context.ReplacePrincipal(new ClaimsPrincipal(identity));
                context.ShouldRenew = true;
            }
            catch (McpServerErrorException)
            {
                // The server itself answered and said this token is no
                // longer valid (logged out elsewhere, revoked, or the
                // account was deleted) — a stale cookie must not keep
                // granting access on the strength of its own say-so.
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
            catch (InvalidOperationException)
            {
                // Couldn't even complete the check (MCP server unreachable,
                // timeout, bad response) — not evidence the session itself
                // is bad. Keep trusting the existing cookie for this request
                // rather than signing the admin out over what might be a
                // one-off network blip: doing that here previously reset
                // HttpContext.User mid-request, which made this SAME
                // request's own antiforgery token — already minted for the
                // identity the cookie carried when the page was rendered —
                // fail validation with a bare 400 (e.g. on Admin's Create
                // User). Worst case, this cycle's revalidation is just
                // retried in revalidationInterval.
            }
        };
    });

builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizePage("/Dashboard");
    options.Conventions.AuthorizePage("/Prompt");
    options.Conventions.AuthorizePage("/Settings");
    options.Conventions.AuthorizePage("/Admin");
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();

// Polled by the progress bar while a create/edit/rollback is running.
app.MapGet("/progress", async (string name, HttpContext context, ServerClient client) =>
{
    var token = context.User.GetSessionToken();
    if (token == null) return Results.Unauthorized();
    try
    {
        return Results.Json(await client.ProgressAsync(name, token));
    }
    catch (InvalidOperationException)
    {
        return Results.Json(new ProgressResultDto(null));
    }
}).RequireAuthorization();

app.Run();
