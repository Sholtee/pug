/********************************************************************************
* Program.cs                                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Linq;

using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;

namespace Pug.Perf
{
    static class Program
    {
        static int Main(string[] args)
        {
            IConfig config =
#if DEBUG
                new DebugInProcessConfig();
#else
                DefaultConfig.Instance;
#endif

            // Apply the power-plan policy to every job without changing its run settings.
            config = config.AddJob
            (
                Job.Default
                    .WithPowerPlan(PowerPlan.UserPowerPlan)
                    .AsMutator()
            );

            Summary[] summaries = BenchmarkSwitcher
                .FromAssembly(typeof(Program).Assembly)
                .Run(args, config)
                .ToArray();

            return summaries.Length > 0 && summaries.All
            (
                summary => !summary.HasCriticalValidationErrors && summary.Reports.All(report => report.Success)
            ) ? 0 : 1;
        }
    }
}
