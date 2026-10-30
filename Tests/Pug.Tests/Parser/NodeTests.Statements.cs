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

        // Equal token values do not identify the declaration. Synthetic streams must retain the
        // exact token supplied as composition metadata.
        [Test]
        public static void Parse_ShouldRejectDoctypeNotIdentifiedByMetadata([Values(false, true)] bool missingMetadata)
        {
            DoctypeToken
                token = new() { SourceSpan = Source(1, 1, 12), Value = "xml" },
                equalToken = new() { SourceSpan = token.SourceSpan, Value = token.Value };
            ComposedTemplate template = new
            (
                [token, new EosToken { SourceSpan = Source(1, 12, 12) }],
                [],
                [],
                [],
                missingMetadata ? null : equalToken
            );
            DiagnosticBag diagnostics = new();

            Assert.That(Parser.TryParse(template, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(diagnostics.ToReadOnlyList()[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(DoctypeToken))));
                    Assert.That(diagnostics.ToReadOnlyList()[0].Code, Is.EqualTo("PUG015"));
                    Assert.That(diagnostics.ToReadOnlyList()[0].Location, Is.EqualTo(token.SourceSpan.Start));
                }
            );
        }

        [Test]
        public static void AcceptDoctype_ShouldConsumeDeclarationOnlyOnce()
        {
            DoctypeToken token = new() { SourceSpan = Source(1, 1, 12), Value = "xml" };
            Parser parser = new(new ComposedTemplate([token], [], [], [], token), new DiagnosticBag());

            Assert.That(parser.AcceptDoctype(token), Is.SameAs(DocType.Xml));
            Assert.That(parser.TryParseWithRecovery(owner => owner.AcceptDoctype(token), null, out DocType? result), Is.False);
            Assert.That(result, Is.Null);
        }

        [Test]
        public static void Parse_ShouldRejectDuplicateDoctype()
        {
            DoctypeToken declaration = new() { SourceSpan = Source(1, 1, 13), Value = "html" };
            ComposedTemplate template = new
            (
                [
                    declaration,
                    new NewlineToken { SourceSpan = Source(2, 1, 1) },
                    new DoctypeToken { SourceSpan = Source(2, 1, 12), Value = "xml" },
                    new EosToken { SourceSpan = Source(2, 12, 12) }
                ],
                [],
                [],
                [],
                declaration
            );

            DiagnosticBag diagnostics = new();
            Parser parser = new(template, diagnostics);

            Assert.That(parser.TryParse(out Document? document), Is.False);
            Assert.That(document, Is.Null);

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
            Diagnostic[] diagnostics = AssertParseDiagnostics("while condition");

            Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
            Assert.That(diagnostics[0].Code, Is.EqualTo("PUG001"));
            Assert.That(diagnostics[0].Document, Is.SameAs(TestDocument));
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
