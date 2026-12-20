/********************************************************************************
* NodeTests.cs                                                                  *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using CodeAnalysis;
    using Compilation;
    using Composition;
    using Lexer;

    internal abstract class NodeTest
    {
        protected static SourceDocument TestDocument { get; } = new("Test.pug");

        protected static SourceSpan Source(int line, int startColumn, int endColumn) => new
        (
            TestDocument,
            new SourceLocation(line, startColumn),
            new SourceLocation(line, endColumn)
        );

        protected static Document ParseDocument(string input)
        {
            using StringReader source = new(input);
            DiagnosticBag diagnostics = new();
            ComposedTemplate composition = TemplateComposer.Compose
            (
                new TemplateCompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(TestDocument),
                    diagnostics
                )
                {
                    SourceReader = source
                }
            );
            Assert.That(Parser.TryParse(composition, diagnostics, out Document? document), Is.True);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(document, Is.Not.Null);
            return document!;
        }

        protected static TNode AssertParses<TNode>(string input) where TNode : Node
        {
            Document document = ParseDocument(input);

            Assert.That(document.Body.Nodes, Has.Count.EqualTo(1));
            Assert.That(document.Body.Nodes[0], Is.TypeOf<TNode>());

            return (TNode) document.Body.Nodes.Single();
        }

        protected static TNode AssertSingle<TNode>(Block block) where TNode : Node
        {
            Assert.That(block.Nodes, Has.Count.EqualTo(1));
            Assert.That(block.Nodes[0], Is.TypeOf<TNode>());

            return (TNode) block.Nodes.Single();
        }

        protected static Diagnostic[] AssertParseDiagnostics(string input)
        {
            using StringReader source = new(input);
            DiagnosticBag diagnostics = new();
            ComposedTemplate composition = TemplateComposer.Compose
            (
                new TemplateCompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(TestDocument),
                    diagnostics
                )
                {
                    SourceReader = source
                }
            );

            Assert.That(Parser.TryParse(composition, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);
            Assert.That(diagnostics.HasErrors, Is.True);
            return [.. diagnostics];
        }
    }
}
