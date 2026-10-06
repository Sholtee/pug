```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33438/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]     : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4
  Job-YLPXKJ : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4

IterationCount=3  WarmupCount=3  

```
| Method | Scenario         | Mean       | Error     | StdDev  | Gen0   | Allocated |
|------- |----------------- |-----------:|----------:|--------:|-------:|----------:|
| **Create** | **Empty**            |   **774.2 ns** |  **13.05 ns** | **0.72 ns** | **0.0286** |     **488 B** |
| **Create** | **EmptyComponents**  | **1,061.9 ns** | **117.76 ns** | **6.45 ns** | **0.0305** |     **520 B** |
| **Create** | **TemplateIdentity** | **1,144.6 ns** |  **76.13 ns** | **4.17 ns** | **0.0362** |     **632 B** |
