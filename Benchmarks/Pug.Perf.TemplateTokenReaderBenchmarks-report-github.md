```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33158/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.400
  [Host]     : .NET 10.0.11 (10.0.11, 10.0.1126.37416), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.11 (10.0.11, 10.0.1126.37416), X64 RyuJIT x86-64-v3


```
| Method            | Mean     | Error    | StdDev   | Gen0   | Gen1   | Allocated |
|------------------ |---------:|---------:|---------:|-------:|-------:|----------:|
| ReadMixedTemplate | 36.22 μs | 0.199 μs | 0.186 μs | 2.1973 | 0.0610 |   36.8 KB |
