```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  Job-XKLIUR : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  WarmupCount=3  

```
| Method | Scenario         | Mean     | Error     | StdDev   | Gen0   | Allocated |
|------- |----------------- |---------:|----------:|---------:|-------:|----------:|
| **Create** | **Empty**            | **320.4 ns** |  **56.69 ns** |  **3.11 ns** | **0.0224** |     **376 B** |
| **Create** | **EmptyComponents**  | **499.4 ns** | **108.24 ns** |  **5.93 ns** | **0.0238** |     **408 B** |
| **Create** | **MixedComponents**  | **615.6 ns** |  **44.50 ns** |  **2.44 ns** | **0.0305** |     **520 B** |
| **Create** | **TemplateIdentity** | **533.2 ns** | **272.16 ns** | **14.92 ns** | **0.0305** |     **520 B** |
