/********************************************************************************
* Program.cs                                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.CommandLine;
using System.Linq;
using System.Text;

using SharpFuzz;

namespace Pug.Fuzz
{
    internal static class Program
    {
        public static int Main(string[] args)
        {
            Argument<string> assembly = new("assembly");
            Option<string> instrumentTarget = new("--target");
            Command instrument = new("--instrument", "Instrument an assembly for fuzzing.") { assembly, instrumentTarget };
            instrument.SetAction
            (
                result =>
                {
                    // SharpFuzz rewrites Pug.dll in a separate process before fuzzing starts,
                    // so the runner passes --target here too. Earlier stages still run, but
                    // the filter determines which coverage guides mutations.
                    //
                    // | Target      | Instrumentation   | Rationale                                       |
                    // | ----------- | ----------------- | ----------------------------------------------- |
                    // | Lexer       | Entire assembly   | No earlier stage competes for coverage.         |
                    // | Composition | Pug.Composition.* | Exclude lexer coverage from mutation guidance.  |
                    // | Parser      | Pug.Parser.*      | Exclude lexer and composition coverage.         |
                    // | Diagnostics | Entire assembly   | Check error reporting across the full pipeline. |
                    string prefix = result.GetValue(instrumentTarget) is ("Parser" or "Composition") and string stage
                        ? $"Pug.{stage}."
                        : string.Empty;

                    Fuzzer.Instrument
                    (
                        result.GetRequiredValue(assembly),
                        name => name.StartsWith(prefix, StringComparison.Ordinal),
                        Options.Value
                    );
                }
            );

            RootCommand command = new("Run a Pug fuzz target. To replay a file, use <file> <target>.")
            {
                CreateTarget("Lexer", LexerTarget.Run),
                CreateTarget("Parser", ParserTarget.Run),
                CreateTarget("Composition", CompositionTarget.Run),
                CreateTarget("Diagnostics", DiagnosticsTarget.Run),
                instrument
            };

            // The native driver passes <target>. Replay passes <file> <target>, and SharpFuzz opens
            // <file> from the original process arguments. Give System.CommandLine just the target
            // for replay so a filename such as --help is treated literally. Keep --instrument <assembly>
            // intact because the assembly can have the same name as a target.
            if
            (
                args is [string first, string target] &&
                first != instrument.Name &&
                command.Subcommands.Any(candidate => candidate != instrument && candidate.Name == target)
            )
                args = [target];

            return command
                .Parse
                (
                    args,
                    new ParserConfiguration
                    {
                        ResponseFileTokenReplacer = null
                    }
                )
                .Invoke
                (
                    new InvocationConfiguration
                    {
                        EnableDefaultExceptionHandler = false
                    }
                );

            static Command CreateTarget(string name, Action<string> run)
            {
                Command target = new(name);
                target.SetAction
                (
                    _ => Fuzzer.LibFuzzer.Run
                    (
                        input => run
                        (
                            Encoding.UTF8.GetString(input)
                        )
                    )
                );
                return target;
            }
        }
    }
}
