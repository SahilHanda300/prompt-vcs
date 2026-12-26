namespace PromptVcs.McpServer.Services;

/// <summary>
/// Storage for user accounts — single responsibility: reading/writing
/// user accounts. No password hashing, no session knowledge, no business
/// rules (e.g. "can't demote the last admin" lives in AuthService, which
/// uses CountAdminsAsync to enforce it, not here).
/// </summary>
public interface IUserRepository
{
    Task<bool> AnyAsync();
    Task<UserAccount?> FindByUsernameAsync(string username);
    Task<List<UserAccount>> ListAllAsync();
    Task<long> CountAdminsAsync();
    Task InsertAsync(UserAccount user);
    Task SetPasswordHashAsync(string username, string passwordHash);
    Task SetUsernameAsync(string oldUsername, string newUsername);
    Task SetIsAdminAsync(string username, bool isAdmin);
    Task DeleteAsync(string username);
}
