```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33438/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]     : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4


```
| Method                     | SourceLength | Mean      | Error    | StdDev   | Median    | Gen0   | Allocated |
|--------------------------- |------------- |----------:|---------:|---------:|----------:|-------:|----------:|
| **ConsumeOneCharacterAtATime** | **4095**         |  **16.05 μs** | **0.245 μs** | **0.217 μs** |  **16.04 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **4096**         |  **15.98 μs** | **0.162 μs** | **0.143 μs** |  **15.99 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **4097**         |  **22.92 μs** | **1.657 μs** | **4.887 μs** |  **26.53 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **65536**        | **246.14 μs** | **2.111 μs** | **1.648 μs** | **246.64 μs** | **0.4883** |   **8.12 KB** |
