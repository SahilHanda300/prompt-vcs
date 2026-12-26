using Microsoft.Data.SqlClient;

namespace PromptVcs.McpServer.Services;

public class SqlUserRepository : IUserRepository
{
    private readonly SqlDatabase _db;

    public SqlUserRepository(SqlDatabase db)
    {
        _db = db;
    }

    public Task<bool> AnyAsync() => _db.ScalarAsync<bool>("dbo.pvcs_User_Any");

    public async Task<UserAccount?> FindByUsernameAsync(string username) =>
        (await _db.QueryAsync("dbo.pvcs_User_Get", Map, ("@Username", username))).FirstOrDefault();

    public Task<List<UserAccount>> ListAllAsync() => _db.QueryAsync("dbo.pvcs_User_List", Map);

    public Task<long> CountAdminsAsync() => _db.ScalarAsync<long>("dbo.pvcs_User_CountAdmins");

    public Task InsertAsync(UserAccount user) =>
        _db.ExecuteAsync("dbo.pvcs_User_Insert",
            ("@Username", user.Username), ("@PasswordHash", user.PasswordHash), ("@IsAdmin", user.IsAdmin));

    public Task SetPasswordHashAsync(string username, string passwordHash) =>
        _db.ExecuteAsync("dbo.pvcs_User_SetPasswordHash", ("@Username", username), ("@PasswordHash", passwordHash));

    public Task SetUsernameAsync(string oldUsername, string newUsername) =>
        _db.ExecuteAsync("dbo.pvcs_User_SetUsername", ("@OldUsername", oldUsername), ("@NewUsername", newUsername));

    public Task SetIsAdminAsync(string username, bool isAdmin) =>
        _db.ExecuteAsync("dbo.pvcs_User_SetIsAdmin", ("@Username", username), ("@IsAdmin", isAdmin));

    public Task DeleteAsync(string username) =>
        _db.ExecuteAsync("dbo.pvcs_User_Delete", ("@Username", username));

    private static UserAccount Map(SqlDataReader r) =>
        new() { Username = r.GetString(0), PasswordHash = r.GetString(1), IsAdmin = r.GetBoolean(2) };
}
