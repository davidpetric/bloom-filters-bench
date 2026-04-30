```

BenchmarkDotNet v0.13.12, Windows 11 (10.0.22631.6199/23H2/2023Update/SunValley3)
AMD Ryzen 5 5600X, 1 CPU, 12 logical and 6 physical cores
.NET SDK 8.0.417
  [Host]   : .NET 8.0.23 (8.0.2325.60607), X64 RyuJIT AVX2
  ShortRun : .NET 8.0.23 (8.0.2325.60607), X64 RyuJIT AVX2

Job=ShortRun  IterationCount=3  LaunchCount=1  
WarmupCount=3  

```
| Method            | Mean         | Error         | StdDev      | Gen0   | Allocated |
|------------------ |-------------:|--------------:|------------:|-------:|----------:|
| MemBloomOnly      |     153.1 ns |      37.72 ns |     2.07 ns | 0.0088 |     150 B |
| RedisBloomOnly    | 361,522.3 ns | 143,860.88 ns | 7,885.50 ns |      - |     284 B |
| SqlOnly           | 473,719.0 ns |  91,422.77 ns | 5,011.19 ns |      - |    4730 B |
| MemBloomPlusSql   | 243,350.9 ns |  93,141.92 ns | 5,105.42 ns |      - |    2525 B |
| RedisBloomPlusSql | 606,900.9 ns |  40,914.72 ns | 2,242.67 ns |      - |    2653 B |
