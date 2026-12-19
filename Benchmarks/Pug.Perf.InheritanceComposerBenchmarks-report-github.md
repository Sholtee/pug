```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 11.0.101
  [Host]   : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  ShortRun : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

Job=ShortRun  PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  
LaunchCount=1  WarmupCount=3  

```
| Method                                  | Depth | Mean         | Error          | StdDev       | Gen0    | Gen1   | Allocated |
|---------------------------------------- |------ |-------------:|---------------:|-------------:|--------:|-------:|----------:|
| **ComposeNestedBlocks**                     | **1**     |   **1,373.4 ns** |       **427.6 ns** |     **23.44 ns** |  **0.2937** |      **-** |   **4.82 KB** |
| ComposeInheritanceChain                 | 1     |   1,372.3 ns |       337.3 ns |     18.49 ns |  0.2937 |      - |   4.82 KB |
| ComposeNestedBlocksWithEmptyReplacement | 1     |   1,742.9 ns |       594.2 ns |     32.57 ns |  0.3948 |      - |   6.48 KB |
| ReplaceNestedBlock                      | 1     |     589.8 ns |       392.7 ns |     21.53 ns |  0.1431 |      - |   2.34 KB |
| **ComposeNestedBlocks**                     | **7**     |   **2,467.9 ns** |     **3,769.0 ns** |    **206.59 ns** |  **0.3548** |      **-** |   **5.83 KB** |
| ComposeInheritanceChain                 | 7     |  17,264.4 ns |    13,483.0 ns |    739.05 ns |  2.2583 | 0.0305 |   36.9 KB |
| ComposeNestedBlocksWithEmptyReplacement | 7     |   3,306.9 ns |     1,119.1 ns |     61.34 ns |  0.4730 |      - |   7.79 KB |
| ReplaceNestedBlock                      | 7     |   2,454.2 ns |       735.9 ns |     40.34 ns |  0.1945 |      - |    3.2 KB |
| **ComposeNestedBlocks**                     | **8**     |   **4,180.6 ns** |     **1,801.8 ns** |     **98.76 ns** |  **0.4044** |      **-** |   **6.63 KB** |
| ComposeInheritanceChain                 | 8     |  32,188.7 ns |    54,167.0 ns |  2,969.07 ns |  2.9297 |      - |  48.33 KB |
| ComposeNestedBlocksWithEmptyReplacement | 8     |   5,734.8 ns |     1,654.8 ns |     90.71 ns |  0.5417 |      - |   8.95 KB |
| ReplaceNestedBlock                      | 8     |   2,211.4 ns |     4,521.5 ns |    247.84 ns |  0.2213 |      - |   3.64 KB |
| **ComposeNestedBlocks**                     | **32**    |   **9,073.5 ns** |    **20,126.4 ns** |  **1,103.19 ns** |  **0.7858** | **0.0076** |  **12.86 KB** |
| ComposeInheritanceChain                 | 32    | 286,362.3 ns | 1,066,014.2 ns | 58,431.83 ns | 22.9492 | 0.4883 | 379.31 KB |
| ComposeNestedBlocksWithEmptyReplacement | 32    |  16,012.2 ns |     5,258.0 ns |    288.21 ns |  1.0681 |      - |  17.48 KB |
| ReplaceNestedBlock                      | 32    |  10,362.0 ns |     2,742.8 ns |    150.34 ns |  0.4730 |      - |   7.81 KB |
