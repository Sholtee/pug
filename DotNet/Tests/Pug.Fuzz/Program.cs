/********************************************************************************
* Program.cs                                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;
using System.Text;

using SharpFuzz;

namespace Pug.Fuzz
{
    internal static class Program
    {
        private static void Main(string[] args)
        {
            if (args is ["--instrument", string assembly])
            {
                Fuzzer.Instrument(assembly, static _ => true, Options.Value);
                return;
            }

            // The native driver passes just the target. For replay, SharpFuzz reads the file in args[0].
            Action<string> run = args.LastOrDefault() switch
            {
                "Lexer" => LexerTarget.Run,
                "Parser" => ParserTarget.Run,
                "Composition" => CompositionTarget.Run,
                "Diagnostics" => DiagnosticsTarget.Run,
                _ => throw new ArgumentOutOfRangeException(nameof(args))
            };

            Fuzzer.LibFuzzer.Run
            (
                input => run
                (
                    Encoding.UTF8.GetString(input)
                )
            );
        }
    }
}
