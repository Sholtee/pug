```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33296/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]     : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3


```
| Method            | Mean     | Error    | StdDev   | Gen0   | Gen1   | Allocated |
|------------------ |---------:|---------:|---------:|-------:|-------:|----------:|
| ReadMixedTemplate | 30.74 μs | 0.416 μs | 0.325 μs | 2.5024 | 0.1831 |  40.94 KB |
