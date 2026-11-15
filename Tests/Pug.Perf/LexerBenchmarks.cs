/********************************************************************************
* LexerBenchmarks.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;
using System.IO;

using BenchmarkDotNet.Attributes;
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Perf
{
    using CodeAnalysis;
    using Lexer;

    [MemoryDiagnoser]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class LexerBenchmarks
    {
        private readonly Lexer _lexer = new(CSharpParseOptions.Latest);

        private string _source = null!;

        [Params("Small.pug", "Medium.pug", "Large.pug")]
        public string Input { get; set; } = null!;

        [GlobalSetup]
        public void Setup()
        {
            using Stream resource = typeof(LexerBenchmarks).Assembly.GetManifestResourceStream($"Pug.Perf.PugFiles.{Input}")!;
            using StreamReader reader = new(resource);

            _source = reader.ReadToEnd();
        }

        [Benchmark]
        public int Tokenize()
        {
            using SourceReader source = new(new StringReader(_source));
            int tokenCount = 0;

            foreach (Token _ in _lexer.Tokenize(source, new DiagnosticBag()))
                tokenCount++;

            return tokenCount;
        }
    }
}
