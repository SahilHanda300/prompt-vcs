using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.SqlClient;
using PromptVcs.Core;

namespace PromptVcs.McpServer.Services;

/// <summary>
/// Singleton wrapper giving the MCP server's tool handlers safe concurrent
/// access to the one prompt store this process owns. PromptService/Pipeline/Qa
/// work on the Store object graph in memory; this class loads it from the SQL
/// Server tables once and, after each mutation, writes back only the prompts
/// that changed, in one transaction. The cache and the single in-process lock
/// assume this is the only server writing to the database.
/// </summary>
public class ServerStore : IServerStore
{
    // Enums as names, so Builds.Status is readable in the database.
    private static readonly JsonSerializerOptions JsonOptions = new() { Converters = { new JsonStringEnumConverter() } };

    private readonly SqlDatabase _db;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private Store? _cache;
    // Each prompt as last read from or written to the database, to tell what changed.
    private Dictionary<string, string> _saved = new();

    public ServerStore(SqlDatabase db)
    {
        _db = db;
    }

    /// <summary>Wipes every prompt, checkpoint, and build record back to empty.</summary>
    public async Task ResetAsync()
    {
        await _lock.WaitAsync();
        try
        {
            await _db.ExecuteAsync("dbo.pvcs_Store_Reset");
            _cache = new Store();
            _saved = new();
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<T> ReadAsync<T>(Func<Store, T> action)
    {
        await _lock.WaitAsync();
        try
        {
            return action(await LoadAsync());
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<T> MutateAsync<T>(Func<Store, Task<T>> action)
    {
        await _lock.WaitAsync();
        try
        {
            var store = await LoadAsync();
            try
            {
                return await action(store);
            }
            finally
            {
                // Always persist, even on failure — a partially-advanced
                // pipeline (e.g. a recorded QA checkpoint before a later
                // step throws) should still be saved.
                await SaveAsync(store);
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task SaveAsync(Store store)
    {
        var current = store.Prompts.ToDictionary(p => p.Key, p => Serialize(p.Value));
        var removed = _saved.Keys.Where(id => !current.ContainsKey(id)).ToList();
        var changed = current.Where(p => _saved.GetValueOrDefault(p.Key) != p.Value).ToList();
        if (removed.Count == 0 && changed.Count == 0) return;

        try
        {
            await using var connection = await _db.OpenAsync();
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();

            foreach (var id in removed)
            {
                await using var delete = SqlDatabase.Procedure(connection, "dbo.pvcs_Prompt_Delete", ("@PromptId", id));
                delete.Transaction = transaction;
                await delete.ExecuteNonQueryAsync();
            }

            foreach (var (_, json) in changed)
            {
                await using var save = SqlDatabase.Procedure(connection, "dbo.pvcs_Prompt_Save");
                save.Transaction = transaction;
                save.Parameters.Add("@Json", SqlDbType.NVarChar, -1).Value = json;
                await save.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
            _saved = current;
        }
        catch
        {
            // The database is the truth: drop the unsaved copy so the next
            // call reloads instead of serving changes that were never stored.
            _cache = null;
            throw;
        }
    }

    private async Task<Store> LoadAsync()
    {
        if (_cache != null) return _cache;

        var store = new Store();
        await using var connection = await _db.OpenAsync();
        await using var command = SqlDatabase.Procedure(connection, "dbo.pvcs_Store_Load");
        await using var r = await command.ExecuteReaderAsync();

        while (await r.ReadAsync())
        {
            var record = new PromptRecord
            {
                Id = r.GetString(0),
                Name = r.GetString(1),
                Owner = Text(r, 2),
                IsFavorite = r.GetBoolean(3),
                Environments = new PromptVcs.Core.Environments { Dev = Number(r, 4), Qa = Number(r, 5), Prod = Number(r, 6) },
            };
            store.Prompts[record.Id] = record;
        }

        await r.NextResultAsync();
        var versions = new Dictionary<(string, int), PromptVersion>();
        while (await r.ReadAsync())
        {
            var version = new PromptVersion(r.GetInt32(1), r.GetString(2), r.GetDateTimeOffset(3));
            store.Prompts[r.GetString(0)].History.Add(version);
            versions[(r.GetString(0), version.Version)] = version;
        }

        await r.NextResultAsync();
        while (await r.ReadAsync())
        {
            versions[(r.GetString(0), r.GetInt32(1))].Attachments
                .Add(new Attachment(r.GetString(2), r.GetString(3), r.GetString(4)));
        }

        await r.NextResultAsync();
        while (await r.ReadAsync())
        {
            var checks = new QaChecks(Check(r, 4), Check(r, 7), Check(r, 10));
            store.Prompts[r.GetString(0)].QaCheckpoints
                .Add(new QaCheckpoint(r.GetInt32(1), r.GetDateTimeOffset(2), r.GetBoolean(3), checks));
        }

        await r.NextResultAsync();
        while (await r.ReadAsync())
        {
            store.Prompts[r.GetString(0)].Builds.Add(new Build(
                r.GetInt32(1), r.GetInt32(2), Text(r, 3), r.GetDateTimeOffset(4),
                Enum.Parse<BuildStatus>(r.GetString(5)), Text(r, 6)));
        }

        _saved = store.Prompts.ToDictionary(p => p.Key, p => Serialize(p.Value));
        _cache = store;
        return store;
    }

    private static string Serialize(PromptRecord record) => JsonSerializer.Serialize(record, JsonOptions);

    private static string? Text(SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);

    private static int? Number(SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetInt32(i);

    private static QaCheckResult Check(SqlDataReader r, int i) =>
        new(r.GetBoolean(i), Text(r, i + 1), r.IsDBNull(i + 2) ? null : r.GetInt64(i + 2));
}
