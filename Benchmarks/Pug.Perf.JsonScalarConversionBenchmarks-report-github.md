```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  Job-XKLIUR : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  WarmupCount=3  

```
| Method               | Mean      | Error     | StdDev    | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|--------------------- |----------:|----------:|----------:|------:|--------:|-------:|----------:|------------:|
| ClrScalarCast        |  1.816 ns | 0.2266 ns | 0.0124 ns |  1.00 |    0.01 |      - |         - |          NA |
| JsonScalarAssignment | 25.033 ns | 2.1946 ns | 0.1203 ns | 13.79 |    0.10 | 0.0014 |      24 B |          NA |
| JsonScalarCast       | 25.778 ns | 2.9615 ns | 0.1623 ns | 14.20 |    0.11 | 0.0014 |      24 B |          NA |
