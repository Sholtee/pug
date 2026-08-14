/********************************************************************************
* Program.cs                                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Linq;

using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;

namespace Pug.Perf
{
    static class Program
    {
        static int Main(string[] args)
        {
            Summary[] summaries = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run
            (
                args,
#if DEBUG
                new DebugInProcessConfig()
#else
                DefaultConfig.Instance
#endif
            ).ToArray();

            return summaries.Length > 0 && summaries.All
            (
                summary => !summary.HasCriticalValidationErrors && summary.Reports.All(report => report.Success)
            ) ? 0 : 1;
        }
    }
}
