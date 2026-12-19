```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  Job-YIJHXA : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  

```
| Method               | Mean     | Error    | StdDev   | Gen0   | Gen1   | Allocated |
|--------------------- |---------:|---------:|---------:|-------:|-------:|----------:|
| ComposeMixedTemplate | 22.25 μs | 0.438 μs | 0.430 μs | 2.8992 | 0.0305 |  47.72 KB |
