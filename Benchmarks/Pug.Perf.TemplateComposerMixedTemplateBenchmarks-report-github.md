```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  Job-YIJHXA : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  

```
| Method               | Mean     | Error    | StdDev   | Gen0   | Gen1   | Allocated |
|--------------------- |---------:|---------:|---------:|-------:|-------:|----------:|
| ComposeMixedTemplate | 25.93 μs | 0.183 μs | 0.171 μs | 2.9297 | 0.1831 |  47.88 KB |
