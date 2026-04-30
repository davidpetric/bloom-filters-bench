using System.Data;
using System.Diagnostics;
using Bogus;
using Microsoft.Data.SqlClient;

const int Total = 500_000;
const int BatchSize = 50_000;

var connStr = Environment.GetEnvironmentVariable("CONSOLEAPP2_DB")
    ?? "Server=localhost,1433;Database=ConsoleApp2Db;User Id=sa;Password=Your_password123!;TrustServerCertificate=True;Encrypt=False;";

Console.WriteLine($"Seeding {Total:N0} users in batches of {BatchSize:N0}…");

var faker = new Faker<UserRow>("en")
    .RuleFor(u => u.UserName, f => f.Internet.UserName() + f.Random.Number(1000, 9999))
    .RuleFor(u => u.Email,    (f, u) => f.Internet.Email(uniqueSuffix: f.Random.Number(0, int.MaxValue).ToString()))
    .RuleFor(u => u.FullName, f => f.Name.FullName())
    .RuleFor(u => u.CreatedAt, f => f.Date.PastOffset(2).UtcDateTime);

await using var conn = new SqlConnection(connStr);
await conn.OpenAsync();

var sw = Stopwatch.StartNew();
for (var sent = 0; sent < Total; sent += BatchSize)
{
    var count = Math.Min(BatchSize, Total - sent);
    var batch = faker.Generate(count);
    var table = BuildDataTable(batch);

    using var bulk = new SqlBulkCopy(conn)
    {
        DestinationTableName = "dbo.Users",
        BatchSize = BatchSize,
        BulkCopyTimeout = 300,
        EnableStreaming = true,
    };
    bulk.ColumnMappings.Add(nameof(UserRow.UserName),  "UserName");
    bulk.ColumnMappings.Add(nameof(UserRow.Email),     "Email");
    bulk.ColumnMappings.Add(nameof(UserRow.FullName),  "FullName");
    bulk.ColumnMappings.Add(nameof(UserRow.CreatedAt), "CreatedAt");

    await bulk.WriteToServerAsync(table);
    Console.WriteLine($"  inserted {sent + count,9:N0} / {Total:N0}  ({sw.Elapsed.TotalSeconds,6:N1}s elapsed)");
}

sw.Stop();
Console.WriteLine($"Done. {Total:N0} rows in {sw.Elapsed.TotalSeconds:N1}s ({Total / sw.Elapsed.TotalSeconds:N0} rows/sec).");

static DataTable BuildDataTable(IReadOnlyList<UserRow> rows)
{
    var t = new DataTable();
    t.Columns.Add(nameof(UserRow.UserName),  typeof(string));
    t.Columns.Add(nameof(UserRow.Email),     typeof(string));
    t.Columns.Add(nameof(UserRow.FullName),  typeof(string));
    t.Columns.Add(nameof(UserRow.CreatedAt), typeof(DateTime));
    t.MinimumCapacity = rows.Count;
    foreach (var r in rows)
        t.Rows.Add(r.UserName, r.Email, r.FullName, r.CreatedAt);
    return t;
}

internal sealed class UserRow
{
    public string UserName { get; set; } = "";
    public string Email { get; set; } = "";
    public string FullName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
