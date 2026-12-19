```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  Job-XKLIUR : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  WarmupCount=3  

```
| Method               | Mean      | Error     | StdDev    | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|--------------------- |----------:|----------:|----------:|------:|--------:|-------:|----------:|------------:|
| ClrScalarCast        |  1.443 ns |  3.067 ns | 0.1681 ns |  1.01 |    0.14 |      - |         - |          NA |
| JsonScalarAssignment | 25.628 ns | 73.348 ns | 4.0205 ns | 17.92 |    3.02 | 0.0014 |      24 B |          NA |
| JsonScalarCast       | 19.068 ns |  5.175 ns | 0.2837 ns | 13.34 |    1.33 | 0.0014 |      24 B |          NA |
