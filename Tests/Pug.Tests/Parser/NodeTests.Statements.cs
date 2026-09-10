/********************************************************************************
* NodeTests.Statements.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;

using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Exceptions;
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class DoctypeNodeTests : NodeTest
    {
        [TestCase("doctype html", "html")]
        [TestCase("doctype", "")]
        public static void Parse_ShouldCreateDoctype(string input, string value)
        {
            DoctypeNode node = AssertParses<DoctypeNode>(input);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, input.Length + 1)));
                    Assert.That(node.Value, Is.EqualTo(value));
                }
            );
        }
    }

    [TestFixture]
    internal sealed class CommentNodeTests : NodeTest
    {
        [TestCase("// Rendered comment", " Rendered comment", true)]
        [TestCase("//- Silent comment", " Silent comment", false)]
        public static void Parse_ShouldCreateComment(string input, string value, bool isRendered)
        {
            CommentNode node = AssertParses<CommentNode>(input);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, input.Length + 1)));
                    Assert.That(node.Value, Is.EqualTo(value));
                    Assert.That(node.IsRendered, Is.EqualTo(isRendered));
                }
            );
        }
    }

    [TestFixture]
    internal sealed class CodeNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateCodeNodeFromInlineStatements()
        {
            CodeNode node = AssertParses<CodeNode>("- var value = GetValue();");

            Assert.That(node.Statements, Has.Count.EqualTo(1));
            Assert.That(node.Statements[0].Syntax.NormalizeWhitespace().ToFullString(), Is.EqualTo("var value = GetValue();"));
        }

        [Test]
        public static void Parse_ShouldCreateCodeNodeFromBlockStatements()
        {
            CodeNode node = AssertParses<CodeNode>("-\n  value++;\n  Consume(value);");

            Assert.That(node.Statements, Has.Count.EqualTo(2));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Statements[0].Syntax.NormalizeWhitespace().ToFullString(), Is.EqualTo("value++;"));
                    Assert.That(node.Statements[1].Syntax.NormalizeWhitespace().ToFullString(), Is.EqualTo("Consume(value);"));
                }
            );
        }
    }

    [TestFixture]
    internal sealed class WhileNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateWhileLoop()
        {
            WhileNode node = AssertParses<WhileNode>("while enumerator.MoveNext(): p= enumerator.Current");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Condition.ToFullString(), Is.EqualTo("enumerator.MoveNext()"));
                    Assert.That(AssertSingle<ElementNode>(node.Body).Name.ToFullString(), Is.EqualTo("\"p\""));
                }
            );
        }

        [Test]
        public static void Parse_ShouldRequireBody()
        {
            SourceException error = AssertParseThrows("while condition");

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
            Assert.That(error.Diagnostics[0].Document, Is.SameAs(TestDocument));
        }
    }

    [TestFixture]
    internal sealed class MixinBlockNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateMixinBlockNode()
        {
            MixinBlockNode node = AssertParses<MixinBlockNode>("block");

            Assert.That(node.Source, Is.EqualTo(Source(1, 1, 6)));
        }
    }
}
