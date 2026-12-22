```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]   : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  ShortRun : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3

Job=ShortRun  PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  
LaunchCount=1  WarmupCount=3  

```
| Method                                  | Depth | Mean         | Error       | StdDev      | Gen0    | Gen1   | Allocated |
|---------------------------------------- |------ |-------------:|------------:|------------:|--------:|-------:|----------:|
| **ComposeNestedBlocks**                     | **1**     |   **1,923.6 ns** |    **347.1 ns** |    **19.03 ns** |  **0.2937** | **0.0019** |   **4.83 KB** |
| ComposeInheritanceChain                 | 1     |   1,924.4 ns |    324.7 ns |    17.80 ns |  0.2937 | 0.0019 |   4.83 KB |
| ComposeNestedBlocksWithEmptyReplacement | 1     |   2,468.2 ns |    573.8 ns |    31.45 ns |  0.3967 |      - |   6.48 KB |
| ReplaceNestedBlock                      | 1     |     881.6 ns |    112.7 ns |     6.18 ns |  0.1431 |      - |   2.35 KB |
| **ComposeNestedBlocks**                     | **7**     |   **3,100.1 ns** |    **318.8 ns** |    **17.48 ns** |  **0.3548** |      **-** |   **5.84 KB** |
| ComposeInheritanceChain                 | 7     |  21,972.1 ns |  6,328.5 ns |   346.89 ns |  2.2583 |      - |  36.91 KB |
| ComposeNestedBlocksWithEmptyReplacement | 7     |   4,313.2 ns |    761.2 ns |    41.73 ns |  0.4730 |      - |    7.8 KB |
| ReplaceNestedBlock                      | 7     |   1,984.2 ns |    548.7 ns |    30.08 ns |  0.1945 |      - |   3.21 KB |
| **ComposeNestedBlocks**                     | **8**     |   **3,467.8 ns** |    **568.3 ns** |    **31.15 ns** |  **0.4044** |      **-** |   **6.63 KB** |
| ComposeInheritanceChain                 | 8     |  26,667.4 ns |  3,834.9 ns |   210.20 ns |  2.9297 | 0.0305 |  48.34 KB |
| ComposeNestedBlocksWithEmptyReplacement | 8     |   4,632.6 ns |    556.7 ns |    30.51 ns |  0.5417 |      - |   8.95 KB |
| ReplaceNestedBlock                      | 8     |   2,147.3 ns |    278.4 ns |    15.26 ns |  0.2213 |      - |   3.65 KB |
| **ComposeNestedBlocks**                     | **32**    |   **8,107.9 ns** |    **990.2 ns** |    **54.27 ns** |  **0.7782** |      **-** |  **12.87 KB** |
| ComposeInheritanceChain                 | 32    | 258,012.3 ns | 71,326.9 ns | 3,909.67 ns | 22.9492 | 0.9766 | 379.32 KB |
| ComposeNestedBlocksWithEmptyReplacement | 32    |  11,904.5 ns |    846.7 ns |    46.41 ns |  1.0681 | 0.0153 |  17.48 KB |
| ReplaceNestedBlock                      | 32    |   6,319.9 ns |    497.2 ns |    27.25 ns |  0.4730 |      - |   7.82 KB |
