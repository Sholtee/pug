```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33158/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.400
  [Host]     : .NET 10.0.11 (10.0.11, 10.0.1126.37416), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.11 (10.0.11, 10.0.1126.37416), X64 RyuJIT x86-64-v3


```
| Method                     | SourceLength | Mean      | Error    | StdDev   | Median    | Gen0   | Allocated |
|--------------------------- |------------- |----------:|---------:|---------:|----------:|-------:|----------:|
| **ConsumeOneCharacterAtATime** | **4095**         |  **19.56 μs** | **0.113 μs** | **0.088 μs** |  **19.54 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **4096**         |  **19.56 μs** | **0.127 μs** | **0.099 μs** |  **19.51 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **4097**         |  **20.11 μs** | **0.400 μs** | **0.780 μs** |  **19.67 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **65536**        | **316.82 μs** | **6.319 μs** | **8.649 μs** | **316.42 μs** | **0.4883** |   **8.12 KB** |
