using System.Data;
using ConsoleApp2.Models;
using Dapper;

namespace ConsoleApp2.Data;

public sealed record IndexInfo(string Name, string TypeDesc, string Cols);

public sealed class UserRepository
{
    private readonly IDbConnection _conn;

    public UserRepository(IDbConnection conn) => _conn = conn;

    public Task<long> CountAsync() =>
        _conn.ExecuteScalarAsync<long>("SELECT COUNT_BIG(1) FROM dbo.Users;");

    public Task<User?> FindByEmailAsync(string email) =>
        _conn.QuerySingleOrDefaultAsync<User>(
            "SELECT TOP 1 Id, UserName, Email, FullName, CreatedAt FROM dbo.Users WHERE Email = @email;",
            new { email });

    public Task<bool> ExistsByEmailAsync(string email) =>
        _conn.ExecuteScalarAsync<bool>(
            "SELECT CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.Users WHERE Email = @email) THEN 1 ELSE 0 END AS BIT);",
            new { email });

    public IEnumerable<string> StreamEmails() =>
        _conn.Query<string>("SELECT Email FROM dbo.Users;", buffered: false);

    public Task<IEnumerable<IndexInfo>> IndexesAsync() =>
        _conn.QueryAsync<IndexInfo>("""
            SELECT i.name        AS Name,
                   i.type_desc   AS TypeDesc,
                   STUFF((
                       SELECT ',' + c.name
                       FROM sys.index_columns ic
                       JOIN sys.columns c
                         ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                       WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                       ORDER BY ic.key_ordinal
                       FOR XML PATH('')
                   ), 1, 1, '')  AS Cols
            FROM sys.indexes i
            WHERE i.object_id = OBJECT_ID('dbo.Users') AND i.index_id > 0;
            """);
}
