/********************************************************************************
* InheritanceComposerBenchmarks.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;

using BenchmarkDotNet.Attributes;

namespace Pug.Perf
{
    using Composition;
    using Lexer;

    [MemoryDiagnoser]
    [ShortRunJob]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class InheritanceComposerBenchmarks
    {
        #region Private
        private ReadOnlyMemory<Token> _root, _layer;

        private static ReadOnlyMemory<Token> Tokenize(string source)
        {
            using SourceReader reader = new(new StringReader(source));
            return (Token[]) [.. Lexer.Tokenize(reader)];
        }
        #endregion

        [Params(1, 8)]
        public int Depth { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            StringBuilder root = new("block leading\n  p Start\n");

            for (int index = 0; index < Depth; index++)
            {
                root.Append(' ', index * 2).Append("block level").Append(index).Append('\n');
                root.Append(' ', (index + 1) * 2).Append("p Default\n");
            }

            root.Append("p After");
            _root = Tokenize(root.ToString());
            _layer = Tokenize("block prepend leading\n  p Before\nblock append level" + (Depth - 1) + "\n  p Appended");
        }

        [Benchmark]
        public int ComposeNestedBlocks()
        {
            InheritanceComposer composer = new(0);
            composer.AddLayer(_layer);
            return composer.Compose(_root).Length;
        }
    }
}
