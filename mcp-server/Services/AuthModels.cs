namespace PromptVcs.McpServer.Services;

public class UserAccount
{
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool IsAdmin { get; set; }
}

public class UserSession
{
    public string Token { get; set; } = "";
    public string Username { get; set; } = "";
    public bool IsAdmin { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
}
