using System.Diagnostics;
using BenchmarkDotNet.Running;
using BloomFilter;
using ConsoleApp2.Benchmarks;
using ConsoleApp2.Data;
using StackExchange.Redis;

await Db.EnsureSchemaAsync();

var conn = Db.Open();
var users = new UserRepository(conn);

var count = await users.CountAsync();
Console.WriteLine($"Users in DB: {count:N0}");

if (count == 0)
{
    Console.WriteLine("No data. Run the seeder first: `dotnet run --project UserSeeder`.");
    return;
}

Console.WriteLine();
Console.WriteLine("Indexes on dbo.Users:");
foreach (var ix in await users.IndexesAsync())
    Console.WriteLine($"  {ix.Name,-30} {ix.TypeDesc,-15} ({ix.Cols})");

var capacity = Math.Max(1000, (int)(count * 1.2));

Console.WriteLine();
Console.WriteLine("Building filters (one-time, untimed by BDN):");

var memSw = Stopwatch.StartNew();
var memBloom = FilterBuilder.Build(capacity, 0.01);
var memLoaded = 0;
foreach (var email in users.StreamEmails())
{
    memBloom.Add(email);
    memLoaded++;
}
memSw.Stop();
Console.WriteLine($"  in-memory bloom : built from {memLoaded:N0} emails in {memSw.ElapsedMilliseconds:N0} ms (capacity={capacity:N0}, fpr=1%)");

var redis = ConnectionMultiplexer.Connect(LookupBenchmarks.RedisHost);
var redisBloom = new RedisBloom(redis.GetDatabase(), LookupBenchmarks.RedisBloomKey);

if (redisBloom.Exists())
{
    Console.WriteLine($"  redis bloom     : already populated (key={LookupBenchmarks.RedisBloomKey}) — skipping rebuild");
}
else
{
    var redisSw = Stopwatch.StartNew();
    redisBloom.Reserve(0.01, capacity);
    redisBloom.AddBatch(users.StreamEmails());
    redisSw.Stop();
    Console.WriteLine($"  redis bloom     : built from {count:N0} emails in {redisSw.ElapsedMilliseconds:N0} ms (capacity={capacity:N0}, fpr=1%)");
}

await conn.DisposeAsync();
redis.Dispose();

Console.WriteLine();
Console.WriteLine("Running BenchmarkDotNet — this takes ~1 minute...");
Console.WriteLine();

BenchmarkRunner.Run<LookupBenchmarks>();
