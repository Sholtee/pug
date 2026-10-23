/********************************************************************************
* NodeTests.Statements.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis;

using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Composition;
    using Exceptions;
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class DocTypeTests
    {
        public static IEnumerable<TestCaseData> WellKnownTypes
        {
            get
            {
                yield return Create("", DocType.Html);
                yield return Create("HTML", DocType.Html);
                yield return Create("xml", DocType.Xml);
                yield return Create("transitional", DocType.Transitional);
                yield return Create("strict", DocType.Strict);
                yield return Create("frameset", DocType.Frameset);
                yield return Create("1.1", DocType.Xhtml11);
                yield return Create("basic", DocType.Basic);
                yield return Create("mobile", DocType.Mobile);
                yield return Create("plist", DocType.Plist);

                static TestCaseData Create(string value, DocType expected) => new TestCaseData(value, expected)
                    .SetName($"{nameof(Parse_ShouldReturnWellKnownType)}({(value.Length is 0 ? "default" : value)})");
            }
        }

        [TestCaseSource(nameof(WellKnownTypes))]
        public static void Parse_ShouldReturnWellKnownType(string value, DocType expected)
        {
            DocType actual = DocType.Parse(value);

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public static void Parse_CustomValueShouldCreateNonTerseModeType()
        {
            DocType actual = DocType.Parse("html PUBLIC custom");

            Assert.Multiple(() =>
            {
                Assert.That(actual.Name, Is.EqualTo("html PUBLIC custom"));
                Assert.That(actual.PublicId, Is.Null);
                Assert.That(actual.SystemId, Is.Null);
                Assert.That(actual.Mode, Is.EqualTo(DocumentMode.NonTerse));
            });
        }
    }

    [TestFixture]
    internal sealed class DoctypeNodeTests : NodeTest
    {
        [TestCase("doctype html", "html", DocumentMode.Html)]
        [TestCase("doctype", "html", DocumentMode.Html)]
        [TestCase("doctype xml", "xml", DocumentMode.Xml)]
        [TestCase("doctype custom", "custom", DocumentMode.NonTerse)]
        public static void Parse_ShouldCreateDoctype(string input, string name, DocumentMode mode)
        {
            Document document = ParseDocument(input);
            DoctypeNode node = AssertSingle<DoctypeNode>(document.Body);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, input.Length + 1)));
                    Assert.That(node.Type.Name, Is.EqualTo(name));
                    Assert.That(node.Type.Mode, Is.EqualTo(mode));
                    Assert.That(document.DocType, Is.SameAs(node.Type));
                }
            );
        }

        [Test]
        public static void Parse_DuplicateDoctypeShouldBeRejected()
        {
            ComposedTemplate template = new
            (
                [
                    new DoctypeToken { SourceSpan = Source(1, 1, 13), Value = "html" },
                    new NewlineToken { SourceSpan = Source(2, 1, 1) },
                    new DoctypeToken { SourceSpan = Source(2, 1, 12), Value = "xml" },
                    new EosToken { SourceSpan = Source(2, 12, 12) }
                ],
                [],
                [],
                []
            );

            DiagnosticBag diagnostics = new();
            Parser parser = new(template, diagnostics);

            Assert.That(parser.Parse(), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.ToReadOnlyList()[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(DoctypeToken))));
                    Assert.That(diagnostics.ToReadOnlyList()[0].Location, Is.EqualTo(new SourceLocation(2, 1)));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(parser.DocumentType, Is.SameAs(DocType.Html));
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
