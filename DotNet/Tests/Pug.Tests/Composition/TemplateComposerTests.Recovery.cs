/********************************************************************************
* TemplateComposerTests.Recovery.cs                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using Moq;
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using CodeAnalysis;
    using Lexer;

    internal sealed partial class TemplateComposerTests
    {
        // A retained expression token keeps neighboring statements available, including across an include boundary.
        [TestCase(false)]
        [TestCase(true)]
        public static void Compose_ShouldRetainTokenStreamWithBodyLexingErrors(bool included)
        {
            const string c_body = "p Before\nif\np After";
            SourceDocument childDocument = new("Child.pug", Path.GetFullPath("Child.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            if (included)
                sourceFactory
                    .Setup(factory => factory(childDocument))
                    .Returns(() => new StringReader(c_body));

            ComposedTemplate result = ComposeText
            (
                included ? "include Child.pug" : c_body,
                included ? new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")) : null,
                sourceFactory.Object
            );
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(tokens.OfType<ConditionToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens.OfType<TagToken>().Count(), Is.EqualTo(2));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(DiagnosticOrigin.Lexer));
                    Assert.That(result.Diagnostics[0].Location!.Value.Line, Is.EqualTo(2));
                }
            );
            sourceFactory.Verify(factory => factory(childDocument), included ? Times.Once() : Times.Never());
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

            ComposedTemplate result = ComposeText
            (
                "extends Middle.pug\nappend content\n  if\n    p Entry",
                entryDocument,
                sourceFactory.Object
            );
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(tokens.OfType<ConditionToken>().Select(static token => token.SourceSpan.Document!.Name), Is.EqualTo(new[] { "Layout.pug", "Middle.pug", "Entry.pug" }));
                    Assert.That(tokens.OfType<ErrorToken>(), Is.Empty);
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Document!.Name), Is.EqualTo(new[] { "Entry.pug", "Middle.pug", "Layout.pug" }));
                    Assert.That
                    (
                        result.Diagnostics.Select(static diagnostic => diagnostic.Location),
                        Is.EqualTo
                        (
                            new SourceLocation?[]
                            {
                                new SourceLocation(3, 5),
                                new SourceLocation(3, 5),
                                new SourceLocation(2, 5)
                            }
                        )
                    );
                    Assert.That(result.Diagnostics.All(static diagnostic => diagnostic.Origin is DiagnosticOrigin.Lexer && diagnostic.Severity is DiagnosticSeverity.Error), Is.True);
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

            ComposedTemplate result = ComposeText
            (
                included
                    ? "main\n  include Child.pug\n  footer End"
                    : "main\n  section\n    ?\n    include Leaf.pug\n    p After\n  footer End",
                entryDocument,
                sourceFactory.Object
            );
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;
            Diagnostic diagnostic = result.Diagnostics.Single();
            string output = TokenWriter.Stringify(tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(output, Is.EqualTo("main\n  section\n    __ERROR__\n    em Leaf\n    p After\n  footer End\n"));
                    Assert.That(tokens.OfType<IncludeToken>(), Is.Empty);
                    Assert.That(tokens.OfType<IndentToken>().Count(), Is.EqualTo(tokens.OfType<OutdentToken>().Count()));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                    Assert.That(diagnostic.Document, Is.EqualTo(included ? childDocument : entryDocument));
                    Assert.That(diagnostic.Location, Is.EqualTo(included ? new SourceLocation(2, 3) : new SourceLocation(3, 5)));
                    Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Lexer));
                    Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Error));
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

            ComposedTemplate result = ComposeText
            (
                $"extends Layout.pug\n{operation} content\n  article\n    ?\n    em Recovered",
                entryDocument,
                sourceFactory.Object
            );
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;
            Diagnostic diagnostic = result.Diagnostics.Single();
            string output = TokenWriter.Stringify(tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(output, Is.EqualTo(expected));
                    Assert.That(tokens.OfType<ErrorToken>().Select(static token => token.SourceSpan.Document), Is.EqualTo(new[] { entryDocument, entryDocument }));
                    Assert.That(tokens.OfType<ErrorToken>().Select(static token => token.SourceSpan.Start), Is.EqualTo(new[] { new SourceLocation(4, 5), new SourceLocation(4, 5) }));
                    Assert.That(tokens.OfType<IndentToken>().Count(), Is.EqualTo(tokens.OfType<OutdentToken>().Count()));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                    Assert.That(diagnostic.Document, Is.EqualTo(entryDocument));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(4, 5)));
                    Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Lexer));
                    Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Error));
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

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(document => document.Name == "Layout.pug")))
                .Returns
                (
                    () => new StringReader("using System.IO\n" + (lexingFailure ? "?\n" : "") + "block content\n  p Default")
                );

            ComposedTemplate result = ComposeText
            (
                "using System.Text\nextends Layout.pug\nblock unknown\n  include Hidden.pug",
                entryDocument,
                sourceFactory.Object
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Tokens, Is.Null);
                    Assert.That(result.Usings.Select(static import => import.NormalizedName), Is.EquivalentTo((string[]) ["System.Text", "System.IO"]));
                    Assert.That(result.Diagnostics.Count(static diagnostic => diagnostic.Origin is DiagnosticOrigin.Composition), Is.EqualTo(1));
                    Assert.That(result.Diagnostics.Count(static diagnostic => diagnostic.Origin is DiagnosticOrigin.Lexer), Is.EqualTo(lexingFailure ? 1 : 0));
                    Assert.That(result.Dependencies.Select(static dependency => dependency.Document!.Name), Is.EquivalentTo(new[] { "Entry.pug", "Layout.pug" }));
                }
            );
            sourceFactory.Verify(factory => factory(It.Is<SourceDocument>(document => document.Name == "Hidden.pug")), Times.Never);
        }

        // An unknown block (PUG020) leaves no tokens. If this template is included,
        // the caller still needs the layout's doctype and source location to report PUG022.
        [Test]
        public static void Compose_ShouldRetainLayoutDoctypeWhenInheritanceFails()
        {
            SourceDocument layout = Document("Layout.pug");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(layout))
                .Returns(() => new StringReader("doctype xml\nmain"));

            ComposedTemplate result = ComposeText
            (
                "extends Layout.pug\nblock missing\n  p Child",
                Document("Entry.pug"),
                sourceFactory.Object
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.Tokens, Is.Null);
                    Assert.That(result.DeclaredDoctype?.Value, Is.EqualTo("xml"));
                    Assert.That(result.DeclaredDoctype?.SourceSpan.Document, Is.EqualTo(layout));
                }
            );
        }

        // A failed include is bounded damage even after a lexer error. Its complete header is
        // replaced, while later includes and siblings retain their original layout.
        [TestCase("include Missing.pug", "Missing.pug", false)]
        [TestCase("include Missing.txt", "Missing.txt", true)]
        [TestCase("include:plain(enabled=true) Missing.pug", "Missing.pug", true)]
        public static void Compose_ShouldRetainIndependentContentAfterIncludeFailure(string directive, string missingPath, bool literal)
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                missingDocument = new(missingPath, Path.GetFullPath(missingPath)),
                leafDocument = new("Leaf.pug", Path.GetFullPath("Leaf.pug"));

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(missingDocument)).Throws<IOException>();
            sourceFactory.Setup(factory => factory(leafDocument)).Returns(() => new StringReader("em Leaf"));

            ComposedTemplate result = ComposeText
            (
                "main\n  ?\n  " + directive + "\n  include Leaf.pug\n  p After\nfooter End",
                entryDocument,
                sourceFactory.Object
            );
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;
            ErrorToken failedInclude = tokens.OfType<ErrorToken>().Last();
            string output = TokenWriter.Stringify(tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(output, Is.EqualTo("main\n  __ERROR__\n  __ERROR__\n  em Leaf\n  p After\nfooter End\n"));
                    Assert.That(tokens.OfType<ErrorToken>().Count(), Is.EqualTo(2));
                    Assert.That(tokens.Any(static token => token is IncludeToken or FilteredIncludeToken or IncludePathToken or AttributeToken), Is.False);
                    Assert.That(tokens.OfType<IndentToken>().Count(), Is.EqualTo(tokens.OfType<OutdentToken>().Count()));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                    Assert.That(failedInclude.SourceSpan.Document, Is.EqualTo(entryDocument));
                    Assert.That(failedInclude.SourceSpan.Start, Is.EqualTo(new SourceLocation(3, 3)));
                    Assert.That(failedInclude.SourceSpan.End, Is.EqualTo(new SourceLocation(3, 3 + directive.Length)));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Origin), Is.EqualTo(new[] { DiagnosticOrigin.Lexer, DiagnosticOrigin.Composition }));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Severity), Has.All.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Document), Has.All.EqualTo(entryDocument));
                    Assert.That
                    (
                        result.Diagnostics.Select(static diagnostic => diagnostic.Location),
                        Is.EqualTo
                        (
                            new SourceLocation?[]
                            {
                                new SourceLocation(2, 3),
                                new SourceLocation
                                (
                                    3,
                                    directive.StartsWith("include:", StringComparison.Ordinal)
                                        ? 3 + directive.IndexOf(missingPath, StringComparison.Ordinal)
                                        : 3
                                )
                            }
                        )
                    );
                    Assert.That(result.Dependencies, Is.EquivalentTo(new[] { new TemplateReference(entryDocument), new TemplateReference(missingDocument, literal), new TemplateReference(leafDocument) }));
                }
            );
            sourceFactory.Verify(factory => factory(missingDocument), Times.Once);
            sourceFactory.Verify(factory => factory(leafDocument), Times.Once);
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

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(childDocument)).Returns(() => new StringReader("using System.Text\np Child"));
            sourceFactory.Setup(factory => factory(missingDocument)).Throws<IOException>();

            ComposedTemplate result = ComposeText
            (
                "using System.IO\ninclude Child.pug\n" + directive,
                entryDocument,
                sourceFactory.Object
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.Tokens, Is.Not.Null);
                    Assert.That
                    (
                        result.Usings.Select(static import => import.NormalizedName),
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

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            if (inherited)
                sourceFactory.Setup(factory => factory(layoutDocument)).Returns(() => new StringReader("doctype xml\ninclude Missing.pug"));
            sourceFactory.Setup(factory => factory(missingDocument)).Throws<IOException>();

            ComposedTemplate result = ComposeText
            (
                inherited ? "extends Layout.pug" : "doctype xml\ninclude Missing.pug",
                entryDocument,
                sourceFactory.Object
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.Tokens, Is.Not.Null);
                    Assert.That(result.DeclaredDoctype, Is.Not.Null);
                    Assert.That(result.DeclaredDoctype!.Value, Is.EqualTo("xml"));
                    Assert.That(result.DeclaredDoctype.SourceSpan.Document, Is.EqualTo(inherited ? layoutDocument : entryDocument));
                    Assert.That(result.DeclaredDoctype.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                    Assert.That(result.Dependencies.Select(static dependency => dependency.Document), Does.Contain(missingDocument));
                }
            );
            sourceFactory.Verify(factory => factory(missingDocument), Times.Once);
        }

        // The fragment containing the closing include remains available, including its
        // later include. Only the cycle-closing reference becomes opaque damage.
        [Test]
        public static void Compose_ShouldRecoverAtClosingIncludeCycle()
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                childDocument = new("Child.pug", Path.GetFullPath("Child.pug")),
                leafDocument = new("Leaf.pug", Path.GetFullPath("Leaf.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(entryDocument)).Returns(() => new StringReader("main\n  include Child.pug\n  footer End"));
            sourceFactory.Setup(factory => factory(childDocument)).Returns(() => new StringReader("section\n  include Entry.pug\n  include Leaf.pug\np ChildAfter"));
            sourceFactory.Setup(factory => factory(leafDocument)).Returns(() => new StringReader("em Leaf"));

            ComposedTemplate result = TemplateComposer.Compose
            (
                new CompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(entryDocument),
                    new DiagnosticBag()
                )
            );
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;
            ErrorToken error = tokens.OfType<ErrorToken>().Single();
            Diagnostic diagnostic = result.Diagnostics.Single();
            string output = TokenWriter.Stringify(tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(output, Is.EqualTo("main\n  section\n    __ERROR__\n    em Leaf\n  p ChildAfter\n  footer End\n"));
                    Assert.That(error.SourceSpan.Document, Is.EqualTo(childDocument));
                    Assert.That(error.SourceSpan.Start, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(error.SourceSpan.End, Is.EqualTo(new SourceLocation(2, 20)));
                    Assert.That(diagnostic.Message, Is.EqualTo("Circular template reference: Entry.pug -> Child.pug -> Entry.pug"));
                    Assert.That(diagnostic.Code, Is.EqualTo("PUG019"));
                    Assert.That(diagnostic.Document, Is.EqualTo(childDocument));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                    Assert.That(tokens.OfType<IndentToken>().Count(), Is.EqualTo(tokens.OfType<OutdentToken>().Count()));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                    Assert.That(result.Dependencies.Select(static dependency => dependency.Document), Is.EquivalentTo(new[] { entryDocument, childDocument, leafDocument }));
                }
            );
            sourceFactory.Verify(factory => factory(entryDocument), Times.Once);
            sourceFactory.Verify(factory => factory(childDocument), Times.Once);
            sourceFactory.Verify(factory => factory(leafDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // Unusable inheritance contributes no partial child body or hidden dependencies.
        // Its caller can replace the include and continue without rediagnosing it.
        [TestCase("p ChildBefore\nextends Layout.pug\ninclude Hidden.pug", null, 2)]
        [TestCase("extends Layout.pug\nextends Other.pug\ninclude Hidden.pug", null, 2)]
        [TestCase("extends Missing.pug\ninclude Hidden.pug", "Missing.pug", 1)]
        [TestCase("extends Child.pug\ninclude Hidden.pug", null, 1)]
        [TestCase("extends Layout.pug\nblock unknown\n  include Hidden.pug", "Layout.pug", 2)]
        public static void Compose_ShouldBoundUnavailableInheritanceAtCallerInclude(string childSource, string? parentPath, int diagnosticLine)
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                childDocument = new("Child.pug", Path.GetFullPath("Child.pug")),
                leafDocument = new("Leaf.pug", Path.GetFullPath("Leaf.pug")),
                layoutDocument = new("Layout.pug", Path.GetFullPath("Layout.pug")),
                missingDocument = new("Missing.pug", Path.GetFullPath("Missing.pug"));

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(childDocument)).Returns(() => new StringReader(childSource));
            sourceFactory.Setup(factory => factory(leafDocument)).Returns(() => new StringReader("em Leaf"));
            if (parentPath == "Layout.pug")
                sourceFactory.Setup(factory => factory(layoutDocument)).Returns(() => new StringReader("block content\n  p Default"));
            if (parentPath == "Missing.pug")
                sourceFactory.Setup(factory => factory(missingDocument)).Throws<IOException>();

            ComposedTemplate result = ComposeText
            (
                "main\n  p Before\n  include Child.pug\n  include Leaf.pug\nfooter End",
                entryDocument,
                sourceFactory.Object
            );
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;
            Diagnostic diagnostic = result.Diagnostics.Single();
            string output = TokenWriter.Stringify(tokens);
            IEnumerable<SourceDocument> expectedDependencies = new[] { entryDocument, childDocument, leafDocument };
            if (parentPath is not null)
                expectedDependencies = expectedDependencies.Append(parentPath == "Layout.pug" ? layoutDocument : missingDocument);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(output, Is.EqualTo("main\n  p Before\n  __ERROR__\n  em Leaf\nfooter End\n"));
                    Assert.That(tokens.OfType<ErrorToken>().Single().SourceSpan.Document, Is.EqualTo(entryDocument));
                    Assert.That(tokens.OfType<ErrorToken>().Single().SourceSpan.Start, Is.EqualTo(new SourceLocation(3, 3)));
                    Assert.That(diagnostic.Document, Is.EqualTo(childDocument));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(diagnosticLine, 1)));
                    Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                    Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(result.Dependencies.Select(static dependency => dependency.Document), Is.EquivalentTo(expectedDependencies));
                    Assert.That(tokens.OfType<IndentToken>().Count(), Is.EqualTo(tokens.OfType<OutdentToken>().Count()));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                }
            );
            sourceFactory.Verify(factory => factory(childDocument), Times.Once);
            sourceFactory.Verify(factory => factory(leafDocument), Times.Once);
            if (parentPath == "Layout.pug")
                sourceFactory.Verify(factory => factory(layoutDocument), Times.Once);
            if (parentPath == "Missing.pug")
                sourceFactory.Verify(factory => factory(missingDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // Standalone block bodies are discarded before include expansion, while sibling
        // includes on either side remain independent and must still be opened.
        [TestCase("include Good.pug\nblock content\n  include Hidden.pug\np After", 2, "em Good\n__ERROR__\np After\n")]
        [TestCase("block content\n  include Hidden.pug\ninclude Good.pug\np After", 1, "__ERROR__\nem Good\np After\n")]
        [TestCase("block content\ninclude Good.pug\np After", 1, "__ERROR__\nem Good\np After\n")]
        [TestCase("block outer\n  block inner\n    include Hidden.pug\ninclude Good.pug\np After", 1, "__ERROR__\nem Good\np After\n")]
        public static void Compose_ShouldDiscardStandaloneBlockBeforeExpandingIncludes(string template, int blockLine, string expected)
        {
            SourceDocument
                entry = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                good = new("Good.pug", Path.GetFullPath("Good.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(good)).Returns(() => new StringReader("em Good"));

            ComposedTemplate result = ComposeText
            (
                template,
                entry,
                sourceFactory.Object
            );
            Assert.That(result.Tokens, Is.Not.Null);
            string output = TokenWriter.Stringify(result.Tokens!);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(output, Is.EqualTo(expected));
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("The \"block\" directive requires template inheritance."));
                    Assert.That(result.Diagnostics[0].Code, Is.EqualTo("PUG021"));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(blockLine, 1)));
                    Assert.That(result.Diagnostics[0].Document, Is.SameAs(entry));
                    Assert.That(result.Dependencies, Is.EquivalentTo(new[] { new TemplateReference(entry), new TemplateReference(good) }));
                }
            );
            sourceFactory.Verify(factory => factory(good), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // Repeated operations must not traverse the same self-reference twice or duplicate its diagnostic.
        [Test]
        public static void Compose_ShouldNotDuplicateCycleDiagnosticForRepeatedBlockOperations()
        {
            SourceDocument document = new("Entry.pug", Path.GetFullPath("Entry.pug"));

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            ComposedTemplate result = ComposeText
            (
                "extends Entry.pug\nblock content\n  p First\nblock content\n  p Second",
                document,
                sourceFactory.Object
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("Circular template reference: Entry.pug -> Entry.pug"));
                }
            );
            sourceFactory.VerifyNoOtherCalls();
        }

        // Repeated operations must preserve the original parent failure instead of replacing it with downstream block errors.
        [Test]
        public static void Compose_ShouldRetainParentLexingFailureWithRepeatedBlockOperations()
        {
            SourceDocument
                entry = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                parent = new("Parent.pug", Path.GetFullPath("Parent.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(parent)).Returns(() => new StringReader("p(\n"));

            ComposedTemplate result = ComposeText
            (
                "extends Parent.pug\nblock content\n  p First\nblock content\n  p Second",
                entry,
                sourceFactory.Object
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Tokens, Is.Null);
                    Assert.That(result.Diagnostics.Count, Is.GreaterThanOrEqualTo(1));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(DiagnosticOrigin.Lexer));
                    Assert.That(result.Dependencies, Is.EquivalentTo(new[] { new TemplateReference(entry), new TemplateReference(parent) }));
                }
            );
            sourceFactory.Verify(factory => factory(parent), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }
    }
}
