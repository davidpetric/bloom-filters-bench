using BenchmarkDotNet.Attributes;
using BloomFilter;
using ConsoleApp2.Data;
using Microsoft.Data.SqlClient;
using StackExchange.Redis;

namespace ConsoleApp2.Benchmarks;

[ShortRunJob]
[MemoryDiagnoser]
public class LookupBenchmarks
{
    public const string RedisHost = "localhost:6379";
    public const string RedisBloomKey = "users:emails:bloom";
    private const int BulkPerSide = 500;

    private string[] _mixed = null!;
    private SqlConnection _conn = null!;
    private UserRepository _users = null!;
    private IBloomFilter _memBloom = null!;
    private ConnectionMultiplexer _redis = null!;
    private RedisBloom _redisBloom = null!;

    [GlobalSetup]
    public void Setup()
    {
        _conn = Db.Open();
        _users = new UserRepository(_conn);

        var count = _users.CountAsync().GetAwaiter().GetResult();
        var capacity = Math.Max(1000, (int)(count * 1.2));

        _memBloom = FilterBuilder.Build(capacity, 0.01);
        foreach (var e in _users.StreamEmails())
            _memBloom.Add(e);

        _redis = ConnectionMultiplexer.Connect(RedisHost);
        _redisBloom = new RedisBloom(_redis.GetDatabase(), RedisBloomKey);
        if (!_redisBloom.Exists())
        {
            _redisBloom.Reserve(0.01, capacity);
            _redisBloom.AddBatch(_users.StreamEmails());
        }

        var positives = _users.StreamEmails().Take(BulkPerSide).ToArray();
        var negatives = Enumerable.Range(0, BulkPerSide)
            .Select(_ => $"ghost-{Guid.NewGuid():N}@example.invalid")
            .ToArray();
        _mixed = positives.Concat(negatives)
            .OrderBy(_ => Random.Shared.Next())
            .ToArray();

        _users.ExistsByEmailAsync(_mixed[0]).GetAwaiter().GetResult();
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _conn.Dispose();
        _redis.Dispose();
    }

    [Benchmark(OperationsPerInvoke = 1000)]
    public int MemBloomOnly()
    {
        var hits = 0;
        for (var i = 0; i < _mixed.Length; i++)
            if (_memBloom.Contains(_mixed[i]))
                hits++;
        return hits;
    }

    [Benchmark(OperationsPerInvoke = 1000)]
    public int RedisBloomOnly()
    {
        var hits = 0;
        for (var i = 0; i < _mixed.Length; i++)
            if (_redisBloom.Contains(_mixed[i]))
                hits++;
        return hits;
    }

    [Benchmark(OperationsPerInvoke = 1000)]
    public async Task<int> SqlOnly()
    {
        var hits = 0;
        for (var i = 0; i < _mixed.Length; i++)
            if (await _users.ExistsByEmailAsync(_mixed[i]))
                hits++;
        return hits;
    }

    [Benchmark(OperationsPerInvoke = 1000)]
    public async Task<int> MemBloomPlusSql()
    {
        var hits = 0;
        for (var i = 0; i < _mixed.Length; i++)
        {
            if (!_memBloom.Contains(_mixed[i])) continue;
            if (await _users.ExistsByEmailAsync(_mixed[i])) hits++;
        }
        return hits;
    }

    [Benchmark(OperationsPerInvoke = 1000)]
    public async Task<int> RedisBloomPlusSql()
    {
        var hits = 0;
        for (var i = 0; i < _mixed.Length; i++)
        {
            if (!_redisBloom.Contains(_mixed[i])) continue;
            if (await _users.ExistsByEmailAsync(_mixed[i])) hits++;
        }
        return hits;
    }
}
