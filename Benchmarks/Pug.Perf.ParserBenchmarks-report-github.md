```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33296/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]     : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3


```
| Method | Input      | Mean        | Error       | StdDev      | Gen0      | Gen1     | Allocated   |
|------- |----------- |------------:|------------:|------------:|----------:|---------:|------------:|
| **Parse**  | **Large.pug**  | **49,522.8 μs** | **1,716.90 μs** | **4,552.97 μs** | **1000.0000** | **500.0000** | **20129.66 KB** |
| **Parse**  | **Medium.pug** |  **5,485.7 μs** |   **109.35 μs** |   **230.66 μs** |  **140.6250** |  **31.2500** |  **2531.19 KB** |
| **Parse**  | **Small.pug**  |    **474.7 μs** |    **25.66 μs** |    **75.65 μs** |   **10.7422** |   **1.9531** |   **176.62 KB** |
