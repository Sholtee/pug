/********************************************************************************
* InheritanceComposerBenchmarks.cs                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;
using System.Text;

using BenchmarkDotNet.Attributes;
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Perf
{
    using CodeAnalysis;
    using Composition;
    using Lexer;

    [MemoryDiagnoser]
    [ShortRunJob]
    public class InheritanceComposerBenchmarks
    {
        private readonly Lexer _lexer = new(CSharpParseOptions.Latest);

        #region Private
        private TokenizedTemplate
            _root = null!,
            _layer = null!,
            _replacement = null!,
            _emptyReplacement = null!;

        private int ComposeBody(InheritanceComposer composer)
        {
            if (!composer.TryCompose(_root, out TokenizedTemplate? layout))
                throw new InvalidOperationException();

            return layout.GetBody().Count;
        }

        private TokenizedTemplate Tokenize(string source)
        {
            using SourceReader reader = new(new StringReader(source));
            return new TokenizedTemplate
            (
                reader,
                new DiagnosticBag(),
                _lexer,
                default
            );
        }
        #endregion

        [Params(1, 7, 8, 32)]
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
            _replacement = Tokenize("block level" + (Depth - 1) + "\n  p Replaced");
            _emptyReplacement = Tokenize("block level" + (Depth - 1));
        }

        [Benchmark]
        public int ComposeNestedBlocks()
        {
            InheritanceComposer composer = new(new DiagnosticBag());
            composer.AddLayer(_layer);
            return ComposeBody(composer);
        }

        [Benchmark]
        public int ComposeInheritanceChain()
        {
            InheritanceComposer composer = new(new DiagnosticBag());

            for (int index = 0; index < Depth; index++)
                composer.AddLayer(_layer);

            return ComposeBody(composer);
        }

        [Benchmark]
        public int ComposeNestedBlocksWithEmptyReplacement()
        {
            InheritanceComposer composer = new(new DiagnosticBag());
            composer.AddLayer(_emptyReplacement);
            composer.AddLayer(_layer);
            return ComposeBody(composer);
        }

        [Benchmark]
        public int ReplaceNestedBlock()
        {
            InheritanceComposer composer = new(new DiagnosticBag());
            composer.AddLayer(_replacement);
            return ComposeBody(composer);
        }
    }
}
