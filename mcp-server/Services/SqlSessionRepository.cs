namespace PromptVcs.McpServer.Services;

public class SqlSessionRepository : ISessionRepository
{
    private readonly SqlDatabase _db;

    public SqlSessionRepository(SqlDatabase db)
    {
        _db = db;
    }

    public async Task<UserSession?> FindByTokenAsync(string token) =>
        (await _db.QueryAsync("dbo.pvcs_Session_Get", r => new UserSession
        {
            Token = r.GetString(0),
            Username = r.GetString(1),
            IsAdmin = r.GetBoolean(2),
            ExpiresAtUtc = DateTime.SpecifyKind(r.GetDateTime(3), DateTimeKind.Utc),
        }, ("@Token", token))).FirstOrDefault();

    public Task InsertAsync(UserSession session) =>
        _db.ExecuteAsync("dbo.pvcs_Session_Insert",
            ("@Token", session.Token), ("@Username", session.Username),
            ("@IsAdmin", session.IsAdmin), ("@ExpiresAtUtc", session.ExpiresAtUtc));

    public Task DeleteByTokenAsync(string token) =>
        _db.ExecuteAsync("dbo.pvcs_Session_Delete", ("@Token", token));

    public Task UpdateUsernameForTokenAsync(string token, string newUsername) =>
        _db.ExecuteAsync("dbo.pvcs_Session_UpdateUsernameForToken", ("@Token", token), ("@NewUsername", newUsername));

    public Task UpdateUsernameForAllAsync(string oldUsername, string newUsername) =>
        _db.ExecuteAsync("dbo.pvcs_Session_UpdateUsernameForAll", ("@OldUsername", oldUsername), ("@NewUsername", newUsername));

    public Task UpdateIsAdminForAllAsync(string username, bool isAdmin) =>
        _db.ExecuteAsync("dbo.pvcs_Session_UpdateIsAdminForAll", ("@Username", username), ("@IsAdmin", isAdmin));

    public Task DeleteAllForUsernameAsync(string username) =>
        _db.ExecuteAsync("dbo.pvcs_Session_DeleteAllForUsername", ("@Username", username));
}
