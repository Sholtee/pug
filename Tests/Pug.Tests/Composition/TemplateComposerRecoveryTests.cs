/********************************************************************************
* TemplateComposerRecoveryTests.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Moq;
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class TemplateComposerRecoveryTests
    {
        // p Before
        // ?             (or an if without its expression)
        // p After
        //
        // Both opaque damage and a retained expression token leave neighboring statements available.
        // The same guarantee applies when this body is reached through an include.
        [TestCase(false, "?", typeof(ErrorToken))]
        [TestCase(true, "?", typeof(ErrorToken))]
        [TestCase(false, "if", typeof(IfToken))]
        [TestCase(true, "if", typeof(IfToken))]
        public static void Compose_ShouldRetainTokenStreamWithBodyLexingErrors(bool included, string damaged, Type expectedType)
        {
            using StringReader
                source = new("p Before\n" + damaged + "\np After"),
                entry = new("include Child.pug");
            SourceDocument childDocument = new("Child.pug", Path.GetFullPath("Child.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            if (included)
                sourceFactory.Setup(factory => factory(childDocument)).Returns(source);

            ComposedTemplate result = included
                ? TemplateComposer.Compose(new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")), entry, sourceFactory.Object)
                : TemplateComposer.Compose(null, source, sourceFactory.Object);
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(tokens.Count(token => token.GetType() == expectedType), Is.EqualTo(1));
                    Assert.That(tokens.OfType<TagToken>().Count(), Is.EqualTo(2));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
                    Assert.That(result.Diagnostics[0].Location!.Value.Line, Is.EqualTo(2));
                }
            );
            if (included)
                sourceFactory.Verify(factory => factory(childDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // Layout.pug -> Middle.pug -> Entry.pug each contributes an if without its expression.
        // Applying the child operations must retain those tokens in layout order while diagnostics
        // keep their original documents and the order in which the sources were read.
        [Test]
        public static void Compose_ShouldRetainInheritanceLexerDiagnostics()
        {
            SourceDocument entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            Dictionary<string, string> sources = new(StringComparer.Ordinal)
            {
                ["Middle.pug"] = "extends Layout.pug\nappend content\n  if\n    p Middle",
                ["Layout.pug"] = "main\n  if\n    p Layout\n  block content\n    p Replaced"
            };
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(document => sources.ContainsKey(document.Name))))
                .Returns((SourceDocument document) => new StringReader(sources[document.Name]));
            using StringReader entry = new("extends Middle.pug\nappend content\n  if\n    p Entry");

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(tokens.OfType<IfToken>().Select(static token => token.SourceSpan.Document!.Name), Is.EqualTo(new[] { "Layout.pug", "Middle.pug", "Entry.pug" }));
                    Assert.That(tokens.OfType<ErrorToken>(), Is.Empty);
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Document!.Name), Is.EqualTo(new[] { "Entry.pug", "Middle.pug", "Layout.pug" }));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Location), Is.EqualTo(new SourceLocation?[] { new(3, 5), new(3, 5), new(2, 5) }));
                    Assert.That(result.Diagnostics.All(static diagnostic => diagnostic.Origin is SourceDiagnosticOrigin.Lexer && diagnostic.Severity is SourceDiagnosticSeverity.Error), Is.True);
                }
            );
        }

        // section
        //   ?
        //   include Leaf.pug
        //   p After
        //
        // Recovery must leave the following include visible to composition. Expanding it must
        // preserve sibling indentation and the damaged source location, including inside an include.
        [TestCase(false)]
        [TestCase(true)]
        public static void Compose_ShouldResolveFollowingIncludeAfterBodyLexingError(bool included)
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                childDocument = new("Child.pug", Path.GetFullPath("Child.pug")),
                leafDocument = new("Leaf.pug", Path.GetFullPath("Leaf.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(leafDocument)).Returns(() => new StringReader("em Leaf"));

            if (included)
                sourceFactory.Setup(factory => factory(childDocument)).Returns(() => new StringReader("section\n  ?\n  include Leaf.pug\n  p After"));

            using StringReader entry = new
            (
                included
                    ? "main\n  include Child.pug\n  footer End"
                    : "main\n  section\n    ?\n    include Leaf.pug\n    p After\n  footer End"
            );

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;
            SourceDiagnostic diagnostic = result.Diagnostics.Single();
            using StringWriter output = new() { NewLine = "\n" };
            new TokenWriter(output).Write(tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(output.ToString(), Is.EqualTo("main\n  section\n    __ERROR__\n    em Leaf\n    p After\n  footer End\n"));
                    Assert.That(tokens.OfType<IncludeToken>(), Is.Empty);
                    Assert.That(tokens.OfType<IndentToken>().Count(), Is.EqualTo(tokens.OfType<OutdentToken>().Count()));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                    Assert.That(diagnostic.Document, Is.EqualTo(included ? childDocument : entryDocument));
                    Assert.That(diagnostic.Location, Is.EqualTo(included ? new SourceLocation(2, 3) : new SourceLocation(3, 5)));
                    Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                }
            );
            sourceFactory.Verify(factory => factory(leafDocument), Times.Once);

            if (included)
                sourceFactory.Verify(factory => factory(childDocument), Times.Once);

            sourceFactory.VerifyNoOtherCalls();
        }

        // The layout declares content twice, at different depths. One child block operation inserts
        // an article containing ? and a valid sibling into both targets. The copies must preserve
        // their balanced structure and source spans without reporting the same source damage twice.
        [TestCase("block", "header\n  article\n    __ERROR__\n    em Recovered\nmain\n  section\n    article\n      __ERROR__\n      em Recovered\nfooter\n")]
        [TestCase("append", "header\n  p Header\n  article\n    __ERROR__\n    em Recovered\nmain\n  section\n    p Main\n    article\n      __ERROR__\n      em Recovered\nfooter\n")]
        [TestCase("prepend", "header\n  article\n    __ERROR__\n    em Recovered\n  p Header\nmain\n  section\n    article\n      __ERROR__\n      em Recovered\n    p Main\nfooter\n")]
        public static void Compose_ShouldReportSingleLexerDiagnosticForRepeatedInheritanceTargets(string operation, string expected)
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                layoutDocument = new("Layout.pug", Path.GetFullPath("Layout.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(layoutDocument))
                .Returns(() => new StringReader("header\n  block content\n    p Header\nmain\n  section\n    block content\n      p Main\nfooter"));
            using StringReader entry = new($"extends Layout.pug\n{operation} content\n  article\n    ?\n    em Recovered");

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;
            SourceDiagnostic diagnostic = result.Diagnostics.Single();
            using StringWriter output = new() { NewLine = "\n" };
            new TokenWriter(output).Write(tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(output.ToString(), Is.EqualTo(expected));
                    Assert.That(tokens.OfType<ErrorToken>().Select(static token => token.SourceSpan.Document), Is.EqualTo(new[] { entryDocument, entryDocument }));
                    Assert.That(tokens.OfType<ErrorToken>().Select(static token => token.SourceSpan.Start), Is.EqualTo(new[] { new SourceLocation(4, 5), new SourceLocation(4, 5) }));
                    Assert.That(tokens.OfType<IndentToken>().Count(), Is.EqualTo(tokens.OfType<OutdentToken>().Count()));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                    Assert.That(diagnostic.Document, Is.EqualTo(entryDocument));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(4, 5)));
                    Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                }
            );
            sourceFactory.Verify(factory => factory(layoutDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // The child overrides an unknown block whose body includes Hidden.pug. An available layout,
        // even one containing recoverable lexer damage, cannot make that operation meaningful.
        // Composition must return unavailable content before opening the hidden include.
        [TestCase(false)]
        [TestCase(true)]
        public static void Compose_ShouldLeaveTokensUnavailableForUnknownBlock(bool lexingFailure)
        {
            SourceDocument entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            using StringReader entry = new("extends Layout.pug\nblock unknown\n  include Hidden.pug");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(document => document.Name == "Layout.pug")))
                .Returns(() => new StringReader((lexingFailure ? "?\n" : "") + "block content\n  p Default"));

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Tokens, Is.Null);
                    Assert.That(result.Diagnostics.Count(static diagnostic => diagnostic.Origin is SourceDiagnosticOrigin.Composition), Is.EqualTo(1));
                    Assert.That(result.Diagnostics.Count(static diagnostic => diagnostic.Origin is SourceDiagnosticOrigin.Lexer), Is.EqualTo(lexingFailure ? 1 : 0));
                    Assert.That(result.Dependencies.Select(static dependency => dependency.Document!.Name), Is.EquivalentTo(new[] { "Entry.pug", "Layout.pug" }));
                }
            );
            sourceFactory.Verify(factory => factory(It.Is<SourceDocument>(document => document.Name == "Hidden.pug")), Times.Never);
        }

        // ?
        // include Missing.pug   (or Missing.txt)
        //
        // The first statement is recoverable, but the missing include prevents a complete output.
        // Preserve both diagnostics and the missing dependency instead of exposing partial tokens.
        [TestCase("Missing.pug")]
        [TestCase("Missing.txt")]
        public static void Compose_ShouldLeaveTokensUnavailableWhenFollowingIncludeCannotBeResolved(string missingPath)
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                missingDocument = new(missingPath, Path.GetFullPath(missingPath));
            using StringReader entry = new("?\ninclude " + missingPath + "\np After");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(missingDocument)).Throws<IOException>();

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Tokens, Is.Null);
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Origin), Is.EqualTo(new[] { SourceDiagnosticOrigin.Lexer, SourceDiagnosticOrigin.Composition }));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Severity), Has.All.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Document), Has.All.EqualTo(entryDocument));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Location), Is.EqualTo(new SourceLocation?[] { new(1, 1), new(2, 1) }));
                    Assert.That(result.Dependencies.Select(static dependency => dependency.Document), Is.EquivalentTo(new[] { entryDocument, missingDocument }));
                }
            );
            sourceFactory.Verify(factory => factory(missingDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // A failed later include must preserve imports already merged from a successful sibling.
        [TestCase("include Missing.pug", "Missing.pug")]
        [TestCase("include Missing.txt", "Missing.txt")]
        [TestCase("include:plain Missing.pug", "Missing.pug")]
        public static void Compose_ShouldRetainUsingsAfterFollowingIncludeFailure(string directive, string missingPath)
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                childDocument = new("Child.pug", Path.GetFullPath("Child.pug")),
                missingDocument = new(missingPath, Path.GetFullPath(missingPath));
            using StringReader entry = new("using System.IO\ninclude Child.pug\n" + directive);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(childDocument)).Returns(() => new StringReader("using System.Text\np Child"));
            sourceFactory.Setup(factory => factory(missingDocument)).Throws<IOException>();

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.Tokens, Is.Null);
                    Assert.That
                    (
                        result.Usings.Select(static name => name.ToFullString()),
                        Is.EquivalentTo((string[]) ["System.IO", "System.Text"])
                    );
                }
            );
            sourceFactory.Verify(factory => factory(childDocument), Times.Once);
            sourceFactory.Verify(factory => factory(missingDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldRetainKnownDoctypeAfterIncludeFailure([Values(false, true)] bool inherited)
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                layoutDocument = new("Layout.pug", Path.GetFullPath("Layout.pug")),
                missingDocument = new("Missing.pug", Path.GetFullPath("Missing.pug"));
            using StringReader entry = new(inherited ? "extends Layout.pug" : "doctype xml\ninclude Missing.pug");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            if (inherited)
                sourceFactory.Setup(factory => factory(layoutDocument)).Returns(() => new StringReader("doctype xml\ninclude Missing.pug"));
            sourceFactory.Setup(factory => factory(missingDocument)).Throws<IOException>();

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.Tokens, Is.Null);
                    Assert.That(result.DeclaredDoctype, Is.Not.Null);
                    Assert.That(result.DeclaredDoctype!.Value, Is.EqualTo("xml"));
                    Assert.That(result.DeclaredDoctype.SourceSpan.Document, Is.EqualTo(inherited ? layoutDocument : entryDocument));
                    Assert.That(result.DeclaredDoctype.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Composition));
                    Assert.That(result.Dependencies.Select(static dependency => dependency.Document), Does.Contain(missingDocument));
                }
            );
            sourceFactory.Verify(factory => factory(missingDocument), Times.Once);
        }

    }
}
