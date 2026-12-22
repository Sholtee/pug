```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  Job-XKLIUR : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  WarmupCount=3  

```
| Method | Scenario         | Mean     | Error     | StdDev   | Gen0   | Allocated |
|------- |----------------- |---------:|----------:|---------:|-------:|----------:|
| **Create** | **Empty**            | **450.4 ns** |  **56.37 ns** |  **3.09 ns** | **0.0224** |     **376 B** |
| **Create** | **EmptyComponents**  | **622.9 ns** | **198.27 ns** | **10.87 ns** | **0.0238** |     **408 B** |
| **Create** | **MixedComponents**  | **817.4 ns** |  **34.72 ns** |  **1.90 ns** | **0.0305** |     **520 B** |
| **Create** | **TemplateIdentity** | **722.1 ns** | **102.18 ns** |  **5.60 ns** | **0.0305** |     **520 B** |
