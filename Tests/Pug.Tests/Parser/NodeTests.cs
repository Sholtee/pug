/********************************************************************************
* NodeTests.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Compilation;
    using Composition;
    using Exceptions;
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
            ComposedTemplate tokens = TemplateComposer.Compose(TestDocument, source, CompilationOptions.Default.SourceFactory).Template;

            return Parser.Parse(tokens);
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

        protected static SourceException AssertParseThrows(string input) => Assert.Throws<SourceException>
        (
            () => ParseDocument(input)
        )!;
    }
}
