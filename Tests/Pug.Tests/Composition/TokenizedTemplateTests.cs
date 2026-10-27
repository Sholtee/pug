/********************************************************************************
* TokenizedTemplateTests.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class TokenizedTemplateTests
    {
        #region Private
        private static TokenizedTemplate Create(string text)
        {
            using SourceReader source = new(new StringReader(text), new SourceDocument("Page.pug"));
            return TokenizedTemplate.Create(source, new DiagnosticBag(), null, CancellationToken.None);
        }

        private static string Render(TokenizedTemplate template)
        {
            using StringWriter output = new() { NewLine = "\n" };
            new TokenWriter(output).Write(template.GetBody());
            return output.ToString();
        }

        private static void AssertIndexesMatchFreshScan(TokenizedTemplate template)
        {
            BodyIndexer indexer = new(template);

            for (int index = 0; index < template.Tokens.Count; index++)
                indexer.Add(template.Tokens[index], index);

            (ImmutableArray<IncludeSlot> Includes, ImmutableArray<BlockSlot> Blocks, ImmutableArray<MixinSlot> TopLevelMixins, ImmutableArray<int> Boundaries) = indexer.Build();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Includes, Is.EqualTo(Includes));
                    Assert.That(template.Blocks, Is.EqualTo(Blocks));
                    Assert.That(template.TopLevelMixins, Is.EqualTo(TopLevelMixins));
                    Assert.That(template.IndexBoundaries, Is.EqualTo(Boundaries));
                }
            );
        }
        #endregion

        [TestCase("")]
        [TestCase("p Body")]
        [TestCase("\n//- Comment\np Body")]
        [TestCase("\n//- Comment\n")]
        public static void Create_ShouldPreserveLexerTokensWithoutPreamble(string text)
        {
            using SourceReader source = new(new StringReader(text), new SourceDocument("Page.pug"));
            Token[] expected = [.. Lexer.Tokenize(source, new DiagnosticBag())];

            TokenizedTemplate template = Create(text);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.GetBody(), Is.EqualTo(expected));
                    Assert.That(template.Usings, Is.Empty);
                    Assert.That(template.Extends, Is.Null);
                }
            );
        }

        [TestCase("doctype", "")]
        [TestCase("using System\n\ndoctype xml\np Body", "xml")]
        public static void Create_ShouldRetainDeclaredDoctypeInTokenStream(string input, string value)
        {
            TokenizedTemplate template = Create(input);
            DoctypeToken declaration = template.Tokens.OfType<DoctypeToken>().Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.DeclaredDoctype, Is.SameAs(declaration));
                    Assert.That(template.DeclaredDoctype!.Value, Is.EqualTo(value));
                    Assert.That(template.GetBody().OfType<DoctypeToken>().Single(), Is.SameAs(declaration));
                }
            );
        }

        // Header extraction records normalized distinct imports and removes their preamble trivia from the body.
        [Test]
        public static void Create_ShouldCanonicalizePreambleImports()
        {
            TokenizedTemplate template = Create("\n//- Before\nusing  System . Text  \n//- Between\nusing global::System . IO\nusing System.Text\n\np Body");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Usings.Select(static name => name.ToFullString()), Is.EquivalentTo((string[]) ["System.Text", "global::System.IO"]));
                    Assert.That(template.GetBody()[0], Is.TypeOf<TagToken>());
                    Assert.That(template.GetBody().OfType<UsingToken>(), Is.Empty);
                    Assert.That(template.GetBody().OfType<SilentCommentToken>(), Is.Empty);
                    Assert.That(template.Extends, Is.Null);
                }
            );
        }

        // Import merging creates a new snapshot while preserving both source snapshots and the body.
        [Test]
        public static void WithAdditionalImports_ShouldProduceMergedSnapshot()
        {
            TokenizedTemplate
                template = Create("using System.Text\ndoctype xml\np Body"),
                incoming = Create("using System.Text\nusing system.text\nusing System.IO");

            TokenizedTemplate result = template.WithAdditionalImports(incoming.Usings, CancellationToken.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.Usings.Select(static name => name.ToFullString()), Is.EquivalentTo((string[]) ["System.Text", "system.text", "System.IO"]));
                    Assert.That(template.Usings.Select(static name => name.ToFullString()), Is.EqualTo((string[]) ["System.Text"]));
                    Assert.That(incoming.Usings.Select(static name => name.ToFullString()), Is.EquivalentTo((string[]) ["System.Text", "system.text", "System.IO"]));
                    Assert.That(Render(result), Is.EqualTo(Render(template)));
                    Assert.That(template.DeclaredDoctype, Is.Not.Null);
                    Assert.That(result.DeclaredDoctype, Is.SameAs(template.DeclaredDoctype));
                }
            );
        }

        // Once extends is recognized as a header, adjacent preamble trivia is not part of the body.
        [TestCase("")]
        [TestCase("using System.Text\n")]
        public static void Create_ShouldExtractExtendsPreamble(string usings)
        {
            TokenizedTemplate template = Create(usings + "\n//- Before\nextends Layout.pug\n//- After\n\np Body");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Extends, Is.Not.Null);
                    Assert.That(template.Extends!.Value, Is.EqualTo("Layout.pug"));
                    Assert.That(template.GetBody()[0], Is.TypeOf<TagToken>());
                    Assert.That(template.GetBody().OfType<ExtendsToken>(), Is.Empty);
                    Assert.That(template.GetBody().OfType<SilentCommentToken>(), Is.Empty);
                }
            );
        }

        [TestCase("using System.Text")]
        [TestCase("using System.Text\n//- Comment\n")]
        [TestCase("extends Layout.pug")]
        [TestCase("using System.Text\nextends Layout.pug\n//- Comment\n")]
        public static void Create_ShouldRetainSingleEndTokenForPreambleOnly(string text)
        {
            TokenizedTemplate template = Create(text);

            Assert.That(template.GetBody().Single(), Is.TypeOf<EosToken>());
        }

        [TestCase("p Body\n")]
        [TestCase("// Visible\n")]
        public static void Create_ShouldLeaveLateExtendsInBody(string prefix)
        {
            TokenizedTemplate template = Create(prefix + "extends Layout.pug");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Extends, Is.Null);
                    Assert.That(template.GetBody().OfType<ExtendsToken>().Single().Value, Is.EqualTo("Layout.pug"));
                }
            );
        }

        [TestCase("p Body\n")]
        [TestCase("// Visible\n")]
        public static void Create_ShouldKeepLateUsingAsTag(string prefix)
        {
            TokenizedTemplate template = Create(prefix + "using System.Text");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Usings, Is.Empty);
                    Assert.That(template.GetBody().OfType<TagToken>().Select(static tag => tag.Value), Does.Contain("using"));
                }
            );
        }

        // The inheritance header ends preamble recognition, so later directives are ordinary body content.
        [TestCase("using System.Text", typeof(TagToken))]
        [TestCase("extends Other.pug", typeof(ExtendsToken))]
        public static void Create_ShouldKeepContentAfterExtendsInBody(string text, Type tokenType)
        {
            TokenizedTemplate template = Create("extends Layout.pug\n//- Comment\n" + text);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Extends!.Value, Is.EqualTo("Layout.pug"));
                    Assert.That(template.Usings, Is.Empty);
                    Assert.That(template.GetBody()[0], Is.TypeOf(tokenType));
                }
            );
        }

        [Test]
        public static void Create_ShouldPreserveSourceSpansAfterPreambleRemoval()
        {
            SourceDocument document = new("LogicalPage.pug", Path.GetFullPath("Page.pug"));
            using SourceReader source = new(new StringReader("using System.Text\nextends Layout.pug\np Body"), document);

            TokenizedTemplate template = TokenizedTemplate.Create(source, new DiagnosticBag(), null, CancellationToken.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Extends!.SourceSpan.Document, Is.SameAs(document));
                    Assert.That(template.Extends.SourceSpan.Start, Is.EqualTo(new SourceLocation(2, 1)));
                    Assert.That(template.GetBody()[0].SourceSpan.Document, Is.SameAs(document));
                    Assert.That(template.GetBody()[0].SourceSpan.Start, Is.EqualTo(new SourceLocation(3, 1)));
                    Assert.That(template.GetBody()[0].SourceSpan.End, Is.EqualTo(new SourceLocation(3, 2)));
                    Assert.That(template.GetBody()[template.GetBody().Count - 1], Is.TypeOf<EosToken>());
                }
            );
        }

        [Test]
        public static void Create_ShouldPropagateCancellation()
        {
            CancellationToken cancellation = new(canceled: true);
            using SourceReader source = new(new StringReader("using System.Text\np Body"));

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => TokenizedTemplate.Create(source, new DiagnosticBag(), null, cancellation))!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellation));
        }

        [Test]
        public static void Create_ShouldReportAllInvalidImports()
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader("using System..Text\nusing System.Linq\nusing\np Body"), document);

            DiagnosticBag diagnostics = new();
            TokenizedTemplate template = TokenizedTemplate.Create(source, diagnostics, null, CancellationToken.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        template.Diagnostics.Select(static diagnostic => diagnostic.Location),
                        Is.EqualTo(new[] { new SourceLocation(1, 14), new SourceLocation(3, 6) })
                    );
                    Assert.That
                    (
                        template.Diagnostics.Select(static diagnostic => diagnostic.Message),
                        Is.EqualTo
                        (
                            new[]
                            {
                                Properties.Resources.UsingToken_InvalidNamespace,
                                string.Format(Properties.Resources.Culture, Properties.Resources.KeywordValueToken_MissingValue, "using")
                            }
                        )
                    );
                    Assert.That(template.IsValid, Is.False);
                    Assert.That(template.Diagnostics, Is.EqualTo(diagnostics));
                    Assert.That(template.Diagnostics.Select(static diagnostic => diagnostic.Document), Has.All.SameAs(document));
                    Assert.That(template.Diagnostics.Select(static diagnostic => diagnostic.Origin), Has.All.EqualTo(SourceDiagnosticOrigin.Lexer));
                }
            );
        }

        [TestCase("extends Base.pug\nextends Other.pug", 2, 1)]
        [TestCase("p Before\nextends Other.pug", 2, 1)]
        [TestCase("block content\n  p Child\nextends Other.pug", 3, 1)]
        public static void Create_ShouldReportMisplacedExtends(string input, int line, int column)
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader(input), document);
            DiagnosticBag diagnostics = new();

            TokenizedTemplate template = TokenizedTemplate.Create(source, diagnostics, null, CancellationToken.None);
            SourceDiagnostic diagnostic = template.Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.IsValid, Is.False);
                    Assert.That(template.Diagnostics, Is.EqualTo(diagnostics));
                    Assert.That(diagnostic.Message, Is.EqualTo(Properties.Resources.TemplateTokenReader_InvalidExtends));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Composition));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(line, column)));
                }
            );
        }

        [Test]
        public static void Create_ShouldReportEveryMisplacedExtends()
        {
            TokenizedTemplate template = Create("extends Base.pug\nextends Other.pug\nextends Last.pug");

            Assert.That
            (
                template.Diagnostics.Select(static diagnostic => diagnostic.Location),
                Is.EqualTo(new[] { new SourceLocation(2, 1), new SourceLocation(3, 1) })
            );
        }

        [TestCase("?", 1, 1)]
        [TestCase("using", 1, 6)]
        [TestCase("using System.Text\np Valid\nif", 3, 3)]
        [TestCase("extends Base.pug\nif", 2, 3)]
        [TestCase("extends Base.pug\nblock content\n  extends Other.pug", 3, 3)]
        public static void Create_ShouldRetainLexerDiagnostics(string input, int line, int column)
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader(input), document);

            TokenizedTemplate template = TokenizedTemplate.Create(source, new DiagnosticBag(), null, CancellationToken.None);
            SourceDiagnostic diagnostic = template.Diagnostics.Single();

            using SourceReader expectedSource = new(new StringReader(input), document);
            DiagnosticBag expectedDiagnostics = new();
            _ = Lexer.Tokenize(expectedSource, expectedDiagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.IsValid, Is.False);
                    Assert.That(template.Diagnostics, Is.EqualTo(expectedDiagnostics));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(line, column)));
                }
            );
        }

        [TestCase("block content\n  main\n    p Body\nfooter", "main\n  p Body\nfooter\n")]
        [TestCase("main\n  block outer\n    section\n      block inner\n        p Body\nfooter", "main\n  section\n    p Body\nfooter\n")]
        [TestCase("block outer\n  block inner\np After", "p After\n")]
        [TestCase("p Before\nblock content\np After", "p Before\n\np After\n")]
        public static void GetBody_ShouldNormalizeBlockBodies(string source, string expected) =>
            Assert.That(Render(Create(source)), Is.EqualTo(expected));

        [Test]
        public static void GetBody_ShouldRemainUsableAfterCanceledNormalization()
        {
            const string c_source = "block content\n  p Body";
            const string c_expected = "p Body\n";
            TokenizedTemplate template = Create(c_source);
            CancellationToken cancellation = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => template.GetBody(cancellation))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(cancellation));
                    Assert.That(Render(template), Is.EqualTo(c_expected));
                }
            );
        }

        [Test]
        public static void Apply_ShouldPreservePublishedBody()
        {
            TokenizedTemplate
                template = Create("main\n  block content\n    p Default\nfooter"),
                replacement = Create("block content\n  p Child");
            Token[] original = [.. template.GetBody()];

            TokenizedTemplate updated = template.Blocks.Single().Apply(replacement.Blocks.Single());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.GetBody(), Is.EqualTo(original));
                    Assert.That(Render(updated), Is.EqualTo("main\n  p Child\nfooter\n"));
                }
            );
        }

        // Applying a block operation publishes a new snapshot without mutating either input snapshot.
        [TestCase("block", "main\n  section\n    p Child\nfooter\n")]
        [TestCase("append", "main\n  p Root\n  section\n    p Child\nfooter\n")]
        [TestCase("prepend", "main\n  section\n    p Child\n  p Root\nfooter\n")]
        public static void Apply_ShouldProduceIndependentSnapshot(string directive, string expected)
        {
            TokenizedTemplate
                template = Create("main\n  block content\n    p Root\nfooter"),
                operation = Create($"{directive} content\n  section\n    p Child");

            TokenizedTemplate updated = template.Blocks.Single().Apply(operation.Blocks.Single());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Render(updated), Is.EqualTo(expected));
                    Assert.That(Render(template), Is.EqualTo("main\n  p Root\nfooter\n"));
                    Assert.That(Render(operation), Is.EqualTo("section\n  p Child\n"));
                }
            );
        }

        // The incoming declaration selects replace, append, or prepend behavior regardless of the target declaration.
        [TestCase("append", "block", "p Child\n")]
        [TestCase("prepend", "append", "p Root\np Child\n")]
        [TestCase("append", "prepend", "p Child\np Root\n")]
        public static void Apply_ShouldUseOperationMode(string targetDirective, string operationDirective, string expected)
        {
            TokenizedTemplate
                template = Create($"{targetDirective} content\n  p Root"),
                operation = Create($"{operationDirective} content\n  p Child");

            Assert.That(Render(template.Blocks.Single().Apply(operation.Blocks.Single())), Is.EqualTo(expected));
        }

        [Test]
        public static void Apply_ShouldPreserveTemplateMetadata([Values("block", "append", "prepend")] string directive, [Values(false, true)] bool declared)
        {
            TokenizedTemplate
                template = Create("using System.Text\n" + (declared ? "doctype xml" : "extends Layout.pug") + "\nblock content\n  p Root"),
                operation = Create($"{directive} content\n  p Child");

            TokenizedTemplate updated = template.Blocks.Single().Apply(operation.Blocks.Single());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.DeclaredDoctype is not null, Is.EqualTo(declared));
                    Assert.That(updated.Blocks.Single().Declaration, Is.SameAs(template.Blocks.Single().Declaration));
                    Assert.That(updated.Usings, Is.EqualTo(template.Usings));
                    Assert.That(updated.Extends, Is.SameAs(template.Extends));
                    Assert.That(updated.DeclaredDoctype, Is.SameAs(template.DeclaredDoctype));
                    Assert.That(updated.Diagnostics, Is.EqualTo(template.Diagnostics));
                    Assert.That(updated.IsValid, Is.EqualTo(template.IsValid));
                }
            );
        }

        [TestCase("block", "p Before\np After\n")]
        [TestCase("append", "p Before\np Root\np After\n")]
        [TestCase("prepend", "p Before\np Root\np After\n")]
        public static void Apply_ShouldRespectModeForEmptyOperation(string directive, string expected)
        {
            TokenizedTemplate
                template = Create("p Before\nblock content\n  p Root\np After"),
                operation = Create($"{directive} content");

            Assert.That(Render(template.Blocks.Single().Apply(operation.Blocks.Single())), Is.EqualTo(expected));
        }

        [TestCase("block")]
        [TestCase("append")]
        [TestCase("prepend")]
        public static void Apply_ShouldPopulateEmptyTarget(string directive)
        {
            TokenizedTemplate
                template = Create("main\n  block content\nfooter"),
                operation = Create($"{directive} content\n  p Child");

            Assert.That(Render(template.Blocks.Single().Apply(operation.Blocks.Single())), Is.EqualTo("main\n  p Child\nfooter\n"));
        }

        // Empty nested declarations must survive an outer edit so a later inheritance layer can target them.
        [TestCase("append", false, "p Root\np Child\n")]
        [TestCase("prepend", false, "p Child\np Root\n")]
        [TestCase("append", true, "p Child\np Root\n")]
        [TestCase("prepend", true, "p Root\np Child\n")]
        public static void Apply_ShouldRetainReplaceableEmptyNestedBlock(string directive, bool nestedInTarget, string expected)
        {
            TokenizedTemplate
                template = Create(nestedInTarget ? "block content\n  block nested" : "block content\n  p Root"),
                operation = Create($"{directive} content\n  " + (nestedInTarget ? "p Root" : "block nested")),
                replacement = Create("block nested\n  p Child");

            TokenizedTemplate combined = template.Blocks[0].Apply(operation.Blocks[0]);
            TokenizedTemplate updated = combined.Blocks.Single(static block => block.Declaration.Value == "nested").Apply(replacement.Blocks.Single());

            Assert.That(Render(updated), Is.EqualTo(expected));
        }

        [TestCase("block")]
        [TestCase("append")]
        [TestCase("prepend")]
        public static void Apply_ShouldPropagateCancellation(string directive)
        {
            TokenizedTemplate
                template = Create("block content\n  p Root"),
                operation = Create($"{directive} content\n  p Child");
            CancellationToken cancellation = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => template.Blocks.Single().Apply(operation.Blocks.Single(), cancellation)
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellation));
        }

        // Each replacement invalidates the old slot collection, so the next edit must use the new snapshot's slots.
        [Test]
        public static void Replace_ShouldUseUpdatedSlotsForSequentialEdits()
        {
            TokenizedTemplate
                template = Create("using System\nextends Layout.pug\nblock content\n  section\n    include First.pug\n  include Second.pug\np After"),
                first = Create("span First"),
                second = Create("em Second");
            string original = Render(template);

            TokenizedTemplate result = template.Includes[0].Replace(first.GetBody());
            result = result.Includes[0].Replace(second.GetBody());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Render(result), Is.EqualTo("section\n  span First\nem Second\np After\n"));
                    Assert.That(result.Includes, Is.Empty);
                    Assert.That(result.Usings, Is.SameAs(template.Usings));
                    Assert.That(result.Extends, Is.SameAs(template.Extends));
                    Assert.That(Render(template), Is.EqualTo(original));
                    Assert.That(template.Includes, Has.Count.EqualTo(2));
                }
            );
        }

        [Test]
        public static void Replace_ShouldIndexInsertedInclude()
        {
            TokenizedTemplate
                template = Create("include First.pug"),
                content = Create("include Nested.pug");

            TokenizedTemplate result = template.Includes[0].Replace(content.GetBody());

            Assert.That(result.Includes.Select(include => include.Declaration.Token.Value), Is.EqualTo(new[] { "Nested.pug" }));
        }

        // Reindexing must rebind shifted include slots and keep them usable for subsequent replacements.
        [TestCase("", "\n")]
        [TestCase("section\n  p Content\np Extra", "section\n  p Content\np Extra\n")]
        public static void Replace_ShouldKeepSurroundingIncludesOperable(string contentSource, string expectedContent)
        {
            TokenizedTemplate
                template = Create("include Before.pug\ninclude Target.pug\ninclude After.pug"),
                content = Create(contentSource),
                before = Create("p Before"),
                after = Create("p After");
            string original = Render(template);

            TokenizedTemplate updated = template.Includes[1].Replace(content.GetBody());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updated.Includes.Select(static include => include.Declaration), Is.EqualTo(new[] { template.Includes[0].Declaration, template.Includes[2].Declaration }));
                    Assert.That(updated.Includes.Select(static include => include.Owner), Has.All.SameAs(updated));
                }
            );

            TokenizedTemplate result = updated.Includes[0].Replace(before.GetBody());
            result = result.Includes[0].Replace(after.GetBody());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Render(result), Is.EqualTo("p Before\n" + expectedContent + "p After\n"));
                    Assert.That(Render(template), Is.EqualTo(original));
                    Assert.That(template.Includes.Select(static include => include.Owner), Has.All.SameAs(template));
                }
            );
        }

        // Reindexing must rebind shifted block slots and keep them usable for subsequent operations.
        [TestCase("", "")]
        [TestCase("section\n  p Content\np Extra", "section\n  p Content\np Extra\n")]
        public static void Replace_ShouldKeepSurroundingBlocksOperable(string contentSource, string expectedContent)
        {
            TokenizedTemplate
                template = Create("block before\n  p Original before\ninclude Target.pug\nblock after\n  p Original after"),
                content = Create(contentSource),
                before = Create("block before\n  p Before"),
                after = Create("block after\n  p After");
            string original = Render(template);

            TokenizedTemplate updated = template.Includes.Single().Replace(content.GetBody());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updated.Blocks.Select(static block => block.Declaration), Is.EqualTo(template.Blocks.Select(static block => block.Declaration)));
                    Assert.That(updated.Blocks.Select(static block => block.Owner), Has.All.SameAs(updated));
                }
            );

            TokenizedTemplate result = updated.Blocks[0].Apply(before.Blocks.Single());
            result = result.Blocks[1].Apply(after.Blocks.Single());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Render(result), Is.EqualTo("p Before\n" + expectedContent + "p After\n"));
                    Assert.That(Render(template), Is.EqualTo(original));
                    Assert.That(template.Blocks.Select(static block => block.Owner), Has.All.SameAs(template));
                }
            );
        }

        // Reindexing must rebind shifted mixin slots without changing the declarations they publish.
        [TestCase("")]
        [TestCase("section\n  p Content\np Extra")]
        public static void Replace_ShouldKeepSurroundingMixinsOperable(string contentSource)
        {
            TokenizedTemplate
                template = Create("mixin before()\n  p Before\ninclude Target.pug\nmixin after()\n  p After\np End"),
                content = Create(contentSource),
                target = Create("p Target");
            string original = Render(template);
            string[] declarations = template.TopLevelMixins.Select(mixin => Render(mixin.Prepend(target))).ToArray();

            TokenizedTemplate updated = template.Includes.Single().Replace(content.GetBody());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updated.TopLevelMixins, Has.Count.EqualTo(2));
                    Assert.That(updated.TopLevelMixins.Select(static mixin => mixin.Declaration), Is.EqualTo(template.TopLevelMixins.Select(static mixin => mixin.Declaration)));
                    Assert.That(updated.TopLevelMixins.Select(static mixin => mixin.Owner), Has.All.SameAs(updated));
                    Assert.That(updated.TopLevelMixins.Select(mixin => Render(mixin.Prepend(target))), Is.EqualTo(declarations));
                    Assert.That(Render(template), Is.EqualTo(original));
                    Assert.That(template.TopLevelMixins.Select(static mixin => mixin.Owner), Has.All.SameAs(template));
                }
            );
        }

        [Test]
        public static void Replace_ShouldPreserveTemplateMetadata([Values(false, true)] bool declared)
        {
            TokenizedTemplate
                template = Create("using System..Text\nusing System.Linq\n" + (declared ? "doctype xml" : "extends Layout.pug") + "\ninclude Target.pug"),
                content = Create("p Content");

            TokenizedTemplate updated = template.Includes.Single().Replace(content.GetBody());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.DeclaredDoctype is not null, Is.EqualTo(declared));
                    Assert.That(updated.Usings, Is.SameAs(template.Usings));
                    Assert.That(updated.Extends, Is.SameAs(template.Extends));
                    Assert.That(updated.DeclaredDoctype, Is.SameAs(template.DeclaredDoctype));
                    Assert.That(updated.Diagnostics, Is.EqualTo(template.Diagnostics));
                    Assert.That(updated.Diagnostics, Is.Not.Empty);
                    Assert.That(updated.IsValid, Is.False);
                }
            );
        }

        [Test]
        public static void Replace_ShouldPropagateCancellation()
        {
            TokenizedTemplate
                template = Create("include First.pug"),
                content = Create("p Content");
            using CancellationTokenSource cancellation = new();
            cancellation.Cancel();

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => template.Includes[0].Replace(content.GetBody(), cancellation.Token)
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellation.Token));
        }

        // Incremental reindexing across nested declarations must produce the same indexes as a full scan.
        [TestCase("block")]
        [TestCase("append")]
        [TestCase("prepend")]
        public static void Apply_ShouldMatchFreshIndexesAfterNestedEdit(string directive)
        {
            TokenizedTemplate
                template = Create("include Before.pug\nmain\n  block content\n    block original\n      include Original.pug\nmixin after()\n  include After.pug"),
                operation = Create($"{directive} content\n  block inserted\n    include Inserted.pug");

            TokenizedTemplate updated = template.Blocks[0].Apply(operation.Blocks.Single(static block => block.Declaration.Value == "content"));

            AssertIndexesMatchFreshScan(updated);
        }

        // Removing a body changes later indexes but must not change their full-scan interpretation.
        [Test]
        public static void Apply_ShouldMatchFreshIndexesAfterClearingBody()
        {
            TokenizedTemplate
                template = Create("p Before\nblock first\n  p First\nblock second\n  p Second\np After\n"),
                operation = Create("block first");

            TokenizedTemplate updated = template.Blocks[0].Apply(operation.Blocks[0]);

            AssertIndexesMatchFreshScan(updated);
        }

        // Prefix insertion shifts every existing range; the optimized indexes must still match a full scan.
        [TestCase("mixin retained()")]
        [TestCase("mixin retained()\n  include Retained.pug\n  block nested\n    p Nested")]
        public static void Prepend_ShouldMatchFreshIndexes(string declaration)
        {
            TokenizedTemplate
                template = Create("include Before.pug\nblock content\n  include Content.pug\nmixin after()\n  p After"),
                source = Create(declaration);

            TokenizedTemplate updated = source.TopLevelMixins.Single().Prepend(template);

            AssertIndexesMatchFreshScan(updated);
        }

        // A bodyless declaration contributes no trailing layout token, so insertion must synthesize a sourced separator.
        [Test]
        public static void Prepend_ShouldSeparateBodylessDeclarationFromTarget()
        {
            TokenizedTemplate
                template = Create("include Target.pug"),
                source = Create("mixin retained()");
            MixinSlot mixin = source.TopLevelMixins.Single();

            TokenizedTemplate updated = mixin.Prepend(template);
            Token separator = updated.Tokens[updated.Includes.Single().Index - 1];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(separator, Is.TypeOf<NewlineToken>());
                    Assert.That(separator.SourceSpan, Is.EqualTo(source.Tokens[mixin.EndIndex - 1].SourceSpan));
                }
            );
        }
        // Replacing an earlier include shifts a filtered sibling's complete header.
        // Reusing both snapshots must retain that header range without mutating either.
        [TestCase("include")]
        [TestCase("include:plain(enabled=true)")]
        public static void Error_ShouldPreserveIncludeSnapshots(string directive)
        {
            TokenizedTemplate original = Create($"p Before\n{directive} Target.pug\ninclude:plain(enabled=true) After.pug\np After");
            string originalOutput = Render(original);
            TokenizedTemplate first = original.Includes[0].Error();
            string firstOutput = Render(first);
            TokenizedTemplate second = first.Includes[0].Error();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Render(second), Is.EqualTo("p Before\n__ERROR__\n__ERROR__\np After\n"));
                    Assert.That(second.Tokens.OfType<ErrorToken>().Count(), Is.EqualTo(2));
                    Assert.That(second.Includes, Is.Empty);
                    Assert.That(Render(original), Is.EqualTo(originalOutput));
                    Assert.That(original.Includes, Has.Count.EqualTo(2));
                    Assert.That(original.Includes.Select(static include => include.Owner), Has.All.SameAs(original));
                    Assert.That(Render(first), Is.EqualTo(firstOutput));
                    Assert.That(first.Includes.Single().Owner, Is.SameAs(first));
                    Assert.That(first.Tokens[first.Includes.Single().StartIndex], Is.TypeOf<FilteredIncludeToken>());
                }
            );
            AssertIndexesMatchFreshScan(second);
        }

        // The closing outdent marks indentation four before it is popped, ending at column five.
        [Test]
        public static void Error_ShouldPreserveBlockSnapshot()
        {
            TokenizedTemplate original = Create("section\n  block content\n    include Hidden.pug\n  p After\nfooter End");
            string originalOutput = Render(original);
            TokenizedTemplate recovered = original.Blocks[0].Error();
            ErrorToken error = recovered.Tokens.OfType<ErrorToken>().Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Render(recovered), Is.EqualTo("section\n  __ERROR__\n  p After\nfooter End\n"));
                    Assert.That(recovered.Includes, Is.Empty);
                    Assert.That(recovered.Blocks, Is.Empty);
                    Assert.That(error.SourceSpan.Start, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(error.SourceSpan.End, Is.EqualTo(new SourceLocation(4, 5)));
                    Assert.That(Render(original), Is.EqualTo(originalOutput));
                    Assert.That(original.Blocks.Single().Owner, Is.SameAs(original));
                    Assert.That(original.Includes.Single().Owner, Is.SameAs(original));
                }
            );
            AssertIndexesMatchFreshScan(recovered);
        }
    }
}
