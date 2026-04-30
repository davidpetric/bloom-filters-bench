# Membership lookup benchmark — Bloom filter vs SQL Server (indexed) vs RedisBloom

Single-key existence check across three backends, measured with [BenchmarkDotNet](https://benchmarkdotnet.org/).

## Setup

| | |
|--|--|
| Dataset | 500,000 fake users seeded with [Bogus](https://github.com/bchavez/Bogus) via `SqlBulkCopy` |
| Lookup column | `Email` (`NVARCHAR(255)`) |
| SQL index | `IX_Users_Email` `NONCLUSTERED` |
| In-memory filter | `BloomFilter.NetCore` 2.4.0 — capacity 600,000, FPR 1% |
| Redis filter | RedisBloom (`bf` module, redis-stack-server) — `BF.RESERVE 0.01 600000`, populated via `BF.MADD` |
| Workload | 1,000 emails per invocation, 50% present / 50% missing, shuffled |
| BDN job | `ShortRunJob` — 3 warmup + 3 measured iterations |
| `OperationsPerInvoke` | 1,000 — reported `Mean` is **per single lookup** |

Each row in the table is the average cost of one membership check.

## Environment

```
BenchmarkDotNet v0.13.12, Windows 11 (10.0.22631.6199/23H2/2023Update/SunValley3)
AMD Ryzen 5 5600X, 1 CPU, 12 logical and 6 physical cores
.NET SDK 8.0.417
  [Host]   : .NET 8.0.23 (8.0.2325.60607), X64 RyuJIT AVX2
  ShortRun : .NET 8.0.23 (8.0.2325.60607), X64 RyuJIT AVX2
```

SQL Server 2022 (Linux) and redis-stack-server both ran in Docker (Rancher Desktop) on the same host, accessed over loopback.

## Results

| Method            |         Mean |         Error |      StdDev |   Gen0 | Allocated |
|------------------ |-------------:|--------------:|------------:|-------:|----------:|
| MemBloomOnly      |     148.5 ns |       8.44 ns |     0.46 ns | 0.0088 |     150 B |
| RedisBloomOnly    | 353,506.4 ns | 119,639.19 ns | 6,557.83 ns |      - |     284 B |
| SqlOnly           | 487,414.2 ns | 176,386.28 ns | 9,668.33 ns |      - |   4,730 B |
| MemBloomPlusSql   | 246,107.6 ns | 159,877.09 ns | 8,763.40 ns |      - |   2,525 B |
| RedisBloomPlusSql | 599,164.5 ns | 133,737.92 ns | 7,330.63 ns |      - |   2,649 B |

### What each row tests

- **MemBloomOnly** — `IBloomFilter.Contains(email)` on the in-process bloom filter. Pure CPU + memory; no I/O.
- **RedisBloomOnly** — `BF.EXISTS` against RedisBloom over loopback TCP. One round trip.
- **SqlOnly** — `SELECT 1 ... WHERE Email = @e` via Dapper, hitting `IX_Users_Email`. One round trip + index seek.
- **MemBloomPlusSql** — gated: `if (memBloom.Contains(e)) sql.ExistsByEmail(e)`. SQL is skipped on bloom misses.
- **RedisBloomPlusSql** — same gating pattern with RedisBloom in front.

## Headline numbers

Normalized to nanoseconds-per-lookup, with the SQL-only baseline as 1×:

| Strategy           |   ns/op | vs SQL (idx) | Notes                                       |
|--------------------|--------:|-------------:|---------------------------------------------|
| In-memory bloom    |     149 |    **3,283×** faster | Pure RAM lookup                     |
| RedisBloom         | 353,506 |        1.4× faster | TCP round trip dominates              |
| SQL (indexed)      | 487,414 |             1.0× | Baseline — TDS round trip + index seek  |
| Mem-bloom + SQL    | 246,108 |        2.0× faster | Skips SQL on the 50% misses           |
| Redis-bloom + SQL  | 599,165 |        0.8× *slower* | Network bloom adds more than it saves |

## Interpretation

- **The in-memory bloom is in another league** — ~149 ns vs ~487 µs. That's ~3,300× faster than an indexed SQL `EXISTS`. Hash-the-key + flip-some-bits beats anything that crosses a network or even a process boundary.
- **The "SQL with index" cost is almost entirely round-trip.** The index seek is microseconds; loopback TDS protocol + driver overhead is hundreds of microseconds. On a remote DB the gap widens further.
- **RedisBloom and SQL are in the same ballpark** at this scale because both are dominated by one network round trip over loopback. RedisBloom only beats SQL when SQL would otherwise have to scan / sort / lock — `EXISTS` against a unique-ish index is already cheap. RedisBloom shines when (a) your downstream call is much heavier than `EXISTS`, or (b) the bloom needs to be **shared** across many app servers.
- **Bloom-gated SQL is a 2× win on a 50/50 mix and scales linearly with miss rate.** At a realistic "is this username taken?" workload (~99% miss), the in-memory bloom skips ~99% of SQL calls — closer to 50× speedup. The win comes from `O(1)` rejection of definite negatives.
- **Stacking RedisBloom in front of SQL is a regression here.** You pay one Redis round trip to *maybe* save one SQL round trip; both cost ~the same so you net negative on a 50/50 mix. Use RedisBloom when the gated work is much more expensive than a Redis hop, or when the bloom is shared infrastructure.
- **Allocations are tiny across the board.** SQL allocates the most (~4.7 KB/op) — Dapper materialization plus driver buffers. The bloom-gated paths cut this in half on misses.

## Reproducing

```bash
docker compose up -d                                # SQL Server + redis-stack
dotnet run --project UserSeeder -c Release          # 500k rows via Bogus + SqlBulkCopy
dotnet run --project ConsoleApp2 -c Release         # builds filters + runs BDN
```

The raw exporter outputs land in `ConsoleApp2/BenchmarkDotNet.Artifacts/results/` — `*.md`, `*.csv`, and `*.html`.
