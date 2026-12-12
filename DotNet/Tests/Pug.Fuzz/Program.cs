/********************************************************************************
* Program.cs                                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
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
            Command instrument = new("--instrument", "Instrument an assembly for fuzzing.") { assembly };
            instrument.SetAction
            (
                result => Fuzzer.Instrument
                (
                    result.GetRequiredValue(assembly),
                    static _ => true,
                    Options.Value
                )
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
