```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33296/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]     : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3


```
| Method                     | SourceLength | Mean      | Error    | StdDev   | Gen0   | Allocated |
|--------------------------- |------------- |----------:|---------:|---------:|-------:|----------:|
| **ConsumeOneCharacterAtATime** | **4095**         |  **39.54 μs** | **0.476 μs** | **0.445 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **4096**         |  **22.68 μs** | **0.453 μs** | **0.976 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **4097**         |  **21.02 μs** | **0.349 μs** | **0.416 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **65536**        | **323.68 μs** | **5.633 μs** | **5.532 μs** | **0.4883** |   **8.12 KB** |
