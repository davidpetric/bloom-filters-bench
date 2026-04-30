using StackExchange.Redis;

namespace ConsoleApp2.Data;

public sealed class RedisBloom
{
    private readonly IDatabase _db;
    private readonly string _key;

    public RedisBloom(IDatabase db, string key)
    {
        _db = db;
        _key = key;
    }

    public bool Exists() => _db.KeyExists(_key);

    public void Reserve(double errorRate, long capacity) =>
        _db.Execute("BF.RESERVE", _key, errorRate, capacity);

    public void Delete() => _db.KeyDelete(_key);

    public bool Contains(string item) =>
        (int)_db.Execute("BF.EXISTS", _key, item) == 1;

    public void AddBatch(IEnumerable<string> items, int batchSize = 1000)
    {
        var args = new List<object> { _key };
        foreach (var item in items)
        {
            args.Add(item);
            if (args.Count - 1 >= batchSize)
            {
                _db.Execute("BF.MADD", args.ToArray());
                args.Clear();
                args.Add(_key);
            }
        }

        if (args.Count > 1)
            _db.Execute("BF.MADD", args.ToArray());
    }
}
