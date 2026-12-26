using System.Data;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace PromptVcs.McpServer.Services;

/// <summary>
/// The local SQL Server database: hands out connections, runs stored
/// procedures, and on startup creates the database and applies the scripts in
/// the repo's SQL folder (copied next to the server's binaries at build time).
/// </summary>
public class SqlDatabase
{
    // Objects must exist before whatever refers to them. Tables are listed one by
    // one because foreign keys need their parent table to be created first.
    private static readonly string[] TableScripts =
        ["pvcs_Users", "pvcs_Sessions", "pvcs_Prompts", "pvcs_PromptVersions", "pvcs_Attachments", "pvcs_QaCheckpoints", "pvcs_Builds"];

    private static readonly string[] ScriptFolders =
        ["DDL/Functions", "DDL/Views", "DDL/StoredProcedures", "DDL/Triggers"];

    private readonly string _connectionString;

    public SqlDatabase(string connectionString)
    {
        _connectionString = connectionString;
    }

    /// Safe to run on every start: tables are only created when missing, and
    /// everything else is CREATE OR ALTER.
    public async Task InitializeAsync()
    {
        await CreateDatabaseIfMissingAsync();

        await using var connection = await OpenAsync();
        var root = Path.Combine(AppContext.BaseDirectory, "SQL");
        var files = TableScripts
            .Select(name => Path.Combine(root, "DML", "Tables", name + ".sql"))
            .Concat(ScriptFolders.SelectMany(folder =>
                Directory.GetFiles(Path.Combine(root, folder), "*.sql").Order(StringComparer.Ordinal)));

        foreach (var file in files)
        {
            // GO is a client-side batch separator, not T-SQL.
            var batches = Regex.Split(await File.ReadAllTextAsync(file), @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            foreach (var batch in batches.Where(b => !string.IsNullOrWhiteSpace(b)))
            {
                await using var command = new SqlCommand(batch, connection);
                await command.ExecuteNonQueryAsync();
            }
        }
    }

    public async Task<SqlConnection> OpenAsync()
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        return connection;
    }

    public static SqlCommand Procedure(SqlConnection connection, string name, params (string Name, object Value)[] parameters)
    {
        var command = new SqlCommand(name, connection) { CommandType = CommandType.StoredProcedure };
        foreach (var (parameterName, value) in parameters)
        {
            command.Parameters.AddWithValue(parameterName, value);
        }
        return command;
    }

    public async Task ExecuteAsync(string procedure, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync();
        await using var command = Procedure(connection, procedure, parameters);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<T> ScalarAsync<T>(string procedure)
    {
        await using var connection = await OpenAsync();
        await using var command = Procedure(connection, procedure);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    public async Task<List<T>> QueryAsync<T>(string procedure, Func<SqlDataReader, T> map, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync();
        await using var command = Procedure(connection, procedure, parameters);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<T>();
        while (await reader.ReadAsync())
        {
            rows.Add(map(reader));
        }
        return rows;
    }

    private async Task CreateDatabaseIfMissingAsync()
    {
        var builder = new SqlConnectionStringBuilder(_connectionString);
        var databaseName = builder.InitialCatalog;
        if (string.IsNullOrEmpty(databaseName))
        {
            throw new InvalidOperationException("The SQL connection string must name a database (\"Database=PROMPT_VCS\").");
        }
        builder.InitialCatalog = "master";

        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(
            "IF DB_ID(@name) IS NULL BEGIN DECLARE @sql NVARCHAR(400) = N'CREATE DATABASE ' + QUOTENAME(@name); EXEC (@sql); END",
            connection);
        command.Parameters.AddWithValue("@name", databaseName);
        await command.ExecuteNonQueryAsync();
    }
}
