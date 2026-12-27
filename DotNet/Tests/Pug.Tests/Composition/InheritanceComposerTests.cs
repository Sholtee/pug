/********************************************************************************
* InheritanceComposerTests.cs                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;
    using Properties;
    using TestUtilities;

    [TestFixture]
    internal sealed class InheritanceComposerTests
    {
        #region Private
        private static TokenizedTemplate Tokenize(string text, string documentName = "Root.pug")
        {
            using StringReader textReader = new(text);
            using SourceReader source = new(textReader, new SourceDocument(documentName));

            return new TokenizedTemplate
            (
                source,
                new DiagnosticBag(),
                TestLexer.Default,
                CancellationToken.None
            );
        }

        private static TokenizedTemplate Compose(TokenizedTemplate root, params IEnumerable<TokenizedTemplate> layers)
        {
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);

            // Layers are supplied in resolution order: the requested template first.
            foreach (TokenizedTemplate layer in layers)
                composer.AddLayer(layer);

            Assert.That(composer.TryCompose(root, out TokenizedTemplate? layout), Is.True);
            Assert.That(diagnostics.HasErrors, Is.False);
            return layout!;
        }

        private static string Compose(string root, params IEnumerable<string> layers)
        {
            TokenizedTemplate result = Compose(Tokenize(root), layers.Select(static layer => Tokenize(layer, "Child.pug")));
            return TokenWriter.Stringify(result.GetBody());
        }

        private static void AssertUnknownBlock(string root, TokenizedTemplate layer, BlockToken declaration)
        {
            DiagnosticBag diagnostics = [];
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer(layer);

            Assert.That(composer.TryCompose(Tokenize(root), out TokenizedTemplate? layout), Is.False);
            Diagnostic error = diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(layout, Is.Null);
                    Assert.That
                    (
                        error.Message,
                        Is.EqualTo
                        (
                            string.Format(Resources.Culture, Resources.TemplateTokenReader_UnknownBlock, declaration.Value)
                        )
                    );
                    Assert.That(error.Code, Is.EqualTo("PUG020"));
                    Assert.That(error.Severity, Is.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(error.Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                    Assert.That(error.Document, Is.SameAs(declaration.SourceSpan.Document));
                    Assert.That(error.Location, Is.EqualTo(declaration.SourceSpan.Start));
                }
            );
        }
        #endregion

        [Test]
        public static void TryCompose_ShouldPreserveOrdinaryTokensWithoutBlocks()
        {
            TokenizedTemplate tokens = Tokenize("main\n  include Partial.pug\nfooter");

            Assert.That(Compose(tokens).GetBody(), Is.EqualTo(tokens.GetBody()));
        }

        [Test]
        public static void TryCompose_ShouldAcceptEmptyRoot()
        {
            Assert.That(Compose(Tokenize("")).GetBody().Single(), Is.TypeOf<EosToken>());
        }

        [Test]
        public static void AddLayer_ShouldAcceptEmptyTemplate()
        {
            TokenizedTemplate root = Tokenize("p Root");

            Assert.That(Compose(root, Tokenize("")).GetBody(), Is.EqualTo(root.GetBody()));
        }

        [Test]
        public static void TryCompose_ShouldThrowOperationCanceledExceptionWhenCanceled()
        {
            CancellationToken cancellation = new(canceled: true);
            TokenizedTemplate root = Tokenize("block content");
            InheritanceComposer composer = new
            (
                new DiagnosticBag()
            );
            composer.AddLayer
            (
                Tokenize("block content")
            );

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => composer.TryCompose(root, out _, cancellation))!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellation));
        }

        [Test]
        public static void TryCompose_ShouldEmitRootBlockDefaultsWithoutDeclarations()
        {
            Assert.That
            (
                Compose("header\nblock content\n  main\n    p Default\nfooter"),
                Is.EqualTo("header\nmain\n  p Default\nfooter\n")
            );
        }

        [TestCase("block content\np After", "\np After\n")]
        [TestCase("p Before\nblock content", "p Before\n")]
        [TestCase("block first\nblock second", "\n")]
        [TestCase("block outer\n  block inner\np After", "p After\n")]
        [TestCase("p Before\nblock outer\n  block inner\np After", "p Before\np After\n")]
        public static void TryCompose_ShouldRemoveEmptyBlocksWithoutConsumingSiblings(string root, string expected) =>
            Assert.That(Compose(root), Is.EqualTo(expected));

        // Layers are registered child-first, but parent edits must establish the body seen by the child.
        [TestCase("append", "p Root\np Parent\np Child\n")]
        [TestCase("prepend", "p Child\np Parent\np Root\n")]
        public static void TryCompose_ShouldApplyParentLayerBeforeChildLayer(string operation, string expected)
        {
            Assert.That
            (
                Compose("block content\n  p Root", $"{operation} content\n  p Child", $"{operation} content\n  p Parent"),
                Is.EqualTo(expected)
            );
        }

        [Test]
        public static void TryCompose_ShouldPreserveMixinSourceOrderWithinLayer()
        {
            TokenizedTemplate
                root = Tokenize("p Root"),
                layer = Tokenize("mixin first()\n  p First\nmixin second()\n  p Second", "Child.pug"),
                result = Compose(root, layer);

            Assert.That
            (
                result.TopLevelMixins.Select(static slot => slot.Declaration),
                Is.EqualTo(new[] { layer.TopLevelMixins[0].Declaration, layer.TopLevelMixins[1].Declaration })
            );
        }

        [Test]
        public static void TryCompose_ShouldOrderMixinsFromChildToRoot()
        {
            TokenizedTemplate
                root = Tokenize("mixin root()\n  p Root"),
                parent = Tokenize("mixin parent()\n  p Parent", "Parent.pug"),
                child = Tokenize("mixin child()\n  p Child", "Child.pug"),
                result = Compose(root, child, parent);

            Assert.That
            (
                result.TopLevelMixins.Select(static slot => slot.Declaration),
                Is.EqualTo
                (
                    new[]
                    {
                        child.TopLevelMixins[0].Declaration,
                        parent.TopLevelMixins[0].Declaration,
                        root.TopLevelMixins[0].Declaration
                    }
                )
            );
        }

        [Test]
        public static void TryCompose_ShouldKeepLayoutPreambleBeforeInheritedMixins()
        {
            const string c_preamble = "\n//- Layout\ndoctype xml\n";

            string result = Compose(c_preamble + "main", "mixin child()\n  img Child", "mixin parent()\n  img Parent");

            Assert.That(result, Is.EqualTo(c_preamble + "mixin child()\n  img Child\nmixin parent()\n  img Parent\nmain\n"));
        }

        // A retained mixin is part of the editable result before later operations in that layer chain run.
        [TestCase(false)]
        [TestCase(true)]
        public static void TryCompose_ShouldOverrideRetainedMixinBlocks(bool sameLayer)
        {
            const string
                c_mixin = "mixin content()\n  block inner\n    em Default",
                c_operation = "block inner\n  strong Override";

            TokenizedTemplate[] layers = sameLayer
                ? [Tokenize(c_mixin + "\n" + c_operation)]
                : [Tokenize(c_operation), Tokenize(c_mixin)];
            TokenizedTemplate result = Compose(Tokenize("p Root"), layers);

            Assert.That(result.GetBody().OfType<TagToken>().Select(static tag => tag.Value), Is.EqualTo(new[] { "strong", "p" }));
        }

        [TestCase("append", "p Root\np First\np Second\n")]
        [TestCase("prepend", "p Second\np First\np Root\n")]
        [TestCase("block", "p Second\n")]
        public static void TryCompose_ShouldApplyRepeatedOperationsInSourceOrder(string operation, string expected)
        {
            Assert.That
            (
                Compose("block content\n  p Root", $"{operation} content\n  p First\n{operation} content\n  p Second"),
                Is.EqualTo(expected)
            );
        }

        [Test]
        public static void TryCompose_ShouldDiscardEarlierNonReplacementOperationsAfterReplacement()
        {
            Assert.That
            (
                Compose("block content\n  p Root", "block content\n  p Child", "prepend content\n  p Parent", "append content\n  p Ancestor"),
                Is.EqualTo("p Child\n")
            );
        }

        [Test]
        public static void TryCompose_ShouldPreserveRootBlockOrderWhenLayerOperationsAreReversed()
        {
            Assert.That
            (
                Compose("block first\n  p First\nblock second\n  p Second", "block second\n  p Two\nblock first\n  p One"),
                Is.EqualTo("p One\np Two\n")
            );
        }

        [Test]
        public static void TryCompose_ShouldApplyOnlyTopLevelLayerBlocks()
        {
            Assert.That
            (
                Compose("block content\n  p Root", "div\n  block ignored\n    p Ignored\nblock content\n  p Child\np Ignored"),
                Is.EqualTo("p Child\n")
            );
        }

        [Test]
        public static void TryCompose_ShouldOverrideNestedRootBlocks()
        {
            Assert.That
            (
                Compose("main\n  block outer\n    section\n      block inner\n        p Default\nfooter", "block inner\n  p Child"),
                Is.EqualTo("main\n  section\n    p Child\nfooter\n")
            );
        }

        [TestCase("block")]
        [TestCase("append")]
        [TestCase("prepend")]
        public static void TryCompose_ShouldAllowChildToOverrideBlocksIntroducedByParent(string operation)
        {
            Assert.That
            (
                Compose("block content", "block added\n  p Child", $"{operation} content\n  section\n    block added\n      p Parent"),
                Is.EqualTo("section\n  p Child\n")
            );
        }

        // Removing a nested body later must not erase layout separators inserted around its enclosing edit.
        [TestCase("prepend", "block outer\n  block inner", "block inner\n  p Child", "p Parent\np Child\n")]
        [TestCase("append", "block outer\n  block inner", "block inner\n  p Child", "p Child\np Parent\n")]
        [TestCase("prepend", "block outer\n  block inner\n    p Root", "block inner", "p Parent\n\n")]
        [TestCase("append", "block outer\n  block inner\n    p Root", "block inner", "\np Parent\n")]
        public static void TryCompose_ShouldRetainInsertedSeparatorsAfterLaterNestedReplacement(string operation, string root, string child, string expected)
        {
            Assert.That(Compose(root, child, $"{operation} outer\n  p Parent"), Is.EqualTo(expected));
        }

        [Test]
        public static void TryCompose_ShouldMakeIntroducedBlocksAvailableToLaterSameLayerOperations()
        {
            Assert.That
            (
                Compose("block content", "block content\n  block added\n    p Default\nblock added\n  p Child"),
                Is.EqualTo("p Child\n")
            );
        }

        [Test]
        public static void TryCompose_ShouldAllowReplacementToReuseRemovedNestedBlockNames()
        {
            Assert.That
            (
                Compose("block content\n  block nested\n    p Root", "block content\n  block nested\n    p Child"),
                Is.EqualTo("p Child\n")
            );
        }

        [Test]
        public static void TryCompose_ShouldRebaseNestedIndentation()
        {
            TokenizedTemplate
                root = Tokenize("main\n  section\n    block content\nfooter"),
                layer = Tokenize("block content\n  article\n    p Child\n  aside", "Child.pug");
            IndentationToken[]
                originalIndentations = [.. layer.GetBody().OfType<IndentationToken>()],
                rebased = [.. Compose(root, layer).GetBody().OfType<IndentationToken>().Where(token => token.SourceSpan.Document == layer.Blocks[0].Declaration.SourceSpan.Document)];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(rebased.Select(static token => token.Width), Is.EqualTo((int[]) [6, 4]));
                    Assert.That(rebased[0], Is.EqualTo(originalIndentations[0] with { Width = 6 }));
                    Assert.That(rebased[1], Is.EqualTo(originalIndentations[1] with { Width = 4 }));
                }
            );
        }

        [Test]
        public static void TryCompose_ShouldNotMutateLayerTokensDuringRebasing()
        {
            TokenizedTemplate
                root = Tokenize("main\n  section\n    block content\nfooter"),
                layer = Tokenize("block content\n  article\n    p Child\n  aside", "Child.pug");
            IndentationToken[] originalIndentations = [.. layer.GetBody().OfType<IndentationToken>()];

            _ = Compose(root, layer);

            Assert.That(layer.GetBody().OfType<IndentationToken>(), Is.EqualTo(originalIndentations));
        }

        [Test]
        public static void TryCompose_ShouldPreserveIncludedTokenIdentityDuringRebasing()
        {
            TokenizedTemplate layer = Tokenize("block content\n  include Partial.pug", "Child.pug");
            IncludeToken include = (IncludeToken) layer.Includes.Single().Declaration.Token;

            Assert.That(Compose(Tokenize("main\n  block content"), layer).GetBody().OfType<IncludeToken>().Single(), Is.SameAs(include));
        }

        [Test]
        public static void TryCompose_ShouldRetainOnlyRootEndOfSourceToken()
        {
            TokenizedTemplate
                root = Tokenize("block content\n  p Root"),
                child = Tokenize("append content\n  p Child", "Child.pug"),
                parent = Tokenize("append content\n  p Parent", "Parent.pug"),
                result = Compose(root, child, parent);

            Assert.That(result.GetBody().OfType<EosToken>().Single(), Is.SameAs(root.GetBody()[^1]));
        }

        // A synthesized separator is attributed to the root body's closing boundary for diagnostics.
        [Test]
        public static void TryCompose_ShouldUseClosingBodyBoundarySourceForInsertedNewline()
        {
            TokenizedTemplate root = Tokenize("block content\n  p Body\np After");
            using SourceReader source = new(new StringReader("block content\n  p Body\np After"), root.Blocks[0].Declaration.SourceSpan.Document);
            OutdentToken boundary = TestLexer.Default.Tokenize(source, new DiagnosticBag()).OfType<OutdentToken>().Single();

            Assert.That
            (
                Compose(root).GetBody().OfType<NewlineToken>().Single(),
                Is.EqualTo(new NewlineToken { SourceSpan = boundary.SourceSpan })
            );
        }

        // The empty outer append removes the inner edit's boundary, so the surviving separator uses the outer boundary.
        [Test]
        public static void TryCompose_ShouldUseOuterBoundaryAfterNestedReplacementAndEmptyAppend()
        {
            TokenizedTemplate root = Tokenize("block outer\n  block inner\n    p Root\np After");
            using SourceReader source = new(new StringReader("block outer\n  block inner\n    p Root\np After"), root.Blocks[0].Declaration.SourceSpan.Document);
            OutdentToken boundary = TestLexer.Default.Tokenize(source, new DiagnosticBag()).OfType<OutdentToken>().Single(static token => token.Width == 0);

            Assert.That
            (
                Compose(root, Tokenize("block inner\n  p Child\nappend outer", "Child.pug")).GetBody().OfType<NewlineToken>().Single(),
                Is.EqualTo(new NewlineToken { SourceSpan = boundary.SourceSpan })
            );
        }

        [TestCase("block content\n  p Body")]
        [TestCase("main\n  block content\n    p Body\nfooter")]
        [TestCase("block content\n  article\n    p Body\nfooter")]
        public static void TryCompose_ShouldNotInsertNewlinesAtExistingBoundaries(string root)
        {
            Assert.That(Compose(Tokenize(root)).GetBody().OfType<NewlineToken>(), Is.Empty);
        }

        [Test]
        public static void TryCompose_ShouldReturnLayoutDespiteEarlierErrors()
        {
            Diagnostic previous = new("TEST001", "Previous error", DiagnosticSeverity.Error);
            DiagnosticBag diagnostics = [previous];
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer
            (
                Tokenize("block content\n  p Child")
            );

            Assert.That(composer.TryCompose(Tokenize("block content"), out TokenizedTemplate? layout), Is.True);
            Assert.That(TokenWriter.Stringify(layout!.GetBody()), Is.EqualTo("p Child\n"));
            Assert.That(diagnostics.Single(), Is.SameAs(previous));
        }

        // Each copy of "p" costs three tokens (indent, tag, outdent). The parent uses
        // all six on two targets. Clearing both bodies in the child cannot refund them.
        [Test]
        public static void TryCompose_ShouldStopAtTheFirstOverBudgetOperationAcrossLayers()
        {
            DiagnosticBag diagnostics = [];
            InheritanceComposer composer = new(diagnostics, maxExpansionTokens: 6);
            composer.AddLayer
            (
                Tokenize("block content\nappend content\n  p\nappend missing", "Child.pug")
            );
            composer.AddLayer
            (
                Tokenize("prepend content\n  p", "Parent.pug")
            );

            Assert.That(composer.TryCompose(Tokenize("block content\nblock content"), out TokenizedTemplate? layout), Is.False);
            Diagnostic error = diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(layout, Is.Null);
                    Assert.That(error.Code, Is.EqualTo("PUG027"));
                    Assert.That(error.Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                    Assert.That(error.Severity, Is.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(error.Document!.Name, Is.EqualTo("Child.pug"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 1)));
                    Assert.That(error.Message, Does.Contain("content").And.Contain("6"));
                }
            );
        }

        [Test]
        public static void TryCompose_ShouldChargeOnlySurvivingReplacementTargets()
        {
            DiagnosticBag diagnostics = [];
            InheritanceComposer composer = new(diagnostics, maxExpansionTokens: 3);
            composer.AddLayer
            (
                Tokenize("block content\n  p")
            );

            Assert.That(composer.TryCompose(Tokenize("block content\n  block content"), out TokenizedTemplate? layout), Is.True);
            Assert.That(TokenWriter.Stringify(layout!.GetBody()), Is.EqualTo("p\n"));
        }

        // Even after the parent's error, its valid replacement introduces a target for the child.
        [Test]
        public static void TryCompose_ShouldReportOnlyMissingTargetsAcrossLayers()
        {
            DiagnosticBag diagnostics = [];
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer
            (
                Tokenize("prepend missingChild\nappend introduced", "Child.pug")
            );
            composer.AddLayer
            (
                Tokenize("append missingParent\nblock content\n  block introduced", "Parent.pug")
            );

            Assert.That(composer.TryCompose(Tokenize("block content"), out TokenizedTemplate? layout), Is.False);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(layout, Is.Null);
                    Assert.That(diagnostics.Select(static error => error.Code), Is.EqualTo(new[] { "PUG020", "PUG020" }));
                    Assert.That(diagnostics.Select(static error => error.Document!.Name), Is.EqualTo(new[] { "Parent.pug", "Child.pug" }));
                    Assert.That(diagnostics.Select(static error => error.Location), Has.All.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("missing")]
        [TestCase("Content")]
        public static void TryCompose_ShouldReportUnknownBlockAtLayerDeclaration(string name)
        {
            TokenizedTemplate layer = Tokenize($"block {name}\n  p Child", "Child.pug");

            AssertUnknownBlock("block content", layer, layer.Blocks[0].Declaration);
        }

        [Test]
        public static void TryCompose_ShouldTreatBlockNamesAsCaseSensitive()
        {
            Assert.That
            (
                Compose("block content\n  p Lower\nblock Content\n  p Upper", "block Content\n  p Child"),
                Is.EqualTo("p Lower\np Child\n")
            );
        }

        [TestCase("block duplicate\n  p First\nblock duplicate\n  p Second", "p First\np Second\n")]
        [TestCase("block duplicate\n  p First\n  block duplicate\n    p Second", "p First\np Second\n")]
        public static void TryCompose_ShouldPreserveDuplicateRootBlockDefaults(string source, string expected) =>
            Assert.That(Compose(source), Is.EqualTo(expected));

        [TestCase("append", "p First\np Second\n")]
        [TestCase("prepend", "p Second\np First\n")]
        public static void TryCompose_ShouldApplyMixedRepeatedOperationsInSourceOrder(string operation, string expected)
        {
            Assert.That
            (
                Compose("block content\n  p Root", $"block content\n  p First\n{operation} content\n  p Second"),
                Is.EqualTo(expected)
            );
        }

        [Test]
        public static void TryCompose_ShouldRejectNestedBlockRemovedByEarlierOperation()
        {
            TokenizedTemplate layer = Tokenize("block outer\n  p Replacement\nblock inner\n  p Child", "Child.pug");

            AssertUnknownBlock("block outer\n  block inner\n    p Root", layer, layer.Blocks[^1].Declaration);
        }

        [Test]
        public static void TryCompose_ShouldRejectOperationBeforeTargetIntroduction()
        {
            TokenizedTemplate layer = Tokenize("block added\n  p Child\nblock content\n  block added", "Child.pug");

            AssertUnknownBlock("block content", layer, layer.Blocks[0].Declaration);
        }

        // The first operation adds a second nested target; the later operation must update both occurrences.
        [TestCase("append")]
        [TestCase("prepend")]
        public static void TryCompose_ShouldTargetOriginalAndIntroducedNestedBlocks(string operation)
        {
            Assert.That
            (
                Compose
                (
                    "block content\n  block nested\n    p Root",
                    $"{operation} content\n  block nested\n    p Child\nblock nested\n  p Updated"
                ),
                Is.EqualTo("p Updated\np Updated\n")
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void TryCompose_ShouldAcceptDuplicateNamesInReplacementBody(bool nested)
        {
            string source = nested
                ? "block content\n  block duplicate\n    block duplicate\n      p Value"
                : "block content\n  block duplicate\n    p Value\n  block duplicate";

            Assert.That(Compose("block content", source), Is.EqualTo("p Value\n"));
        }

        [TestCase("block", "header\n  p Child\nmain\n  section\n    p Child\nfooter\n")]
        [TestCase("append", "header\n  p Header\n  p Child\nmain\n  section\n    p Main\n    p Child\nfooter\n")]
        [TestCase("prepend", "header\n  p Child\n  p Header\nmain\n  section\n    p Child\n    p Main\nfooter\n")]
        public static void TryCompose_ShouldApplyOperationAtEachRepeatedTargetIndentation(string operation, string expected)
        {
            Assert.That
            (
                Compose
                (
                    "header\n  block content\n    p Header\nmain\n  section\n    block content\n      p Main\nfooter",
                    $"{operation} content\n  p Child"
                ),
                Is.EqualTo(expected)
            );
        }

        // Replacing the outer target removes its nested target; append and prepend leave both eligible.
        [TestCase("block", "p Child\np After\n")]
        [TestCase("append", "p Outer\nsection\n  p Inner\n  p Child\n\np Child\np After\n")]
        [TestCase("prepend", "p Child\np Outer\nsection\n  p Child\n  p Inner\n\np After\n")]
        public static void TryCompose_ShouldApplyOperationToSurvivingNestedTargets(string operation, string expected)
        {
            Assert.That
            (
                Compose
                (
                    "block content\n  p Outer\n  section\n    block content\n      p Inner\np After",
                    $"{operation} content\n  p Child"
                ),
                Is.EqualTo(expected)
            );
        }

        [TestCase("block")]
        [TestCase("append")]
        [TestCase("prepend")]
        public static void TryCompose_ShouldNotRetargetSameNameBlockInsertedByCurrentOperation(string operation)
        {
            Assert.That
            (
                Compose("block content", $"{operation} content\n  section\n    block content\n      p Inserted"),
                Is.EqualTo("section\n  p Inserted\n")
            );
        }

        [Test]
        public static void TryCompose_ShouldUpdateEveryCopiedNestedOccurrenceWithLaterOperation()
        {
            Assert.That
            (
                Compose
                (
                    "header\n  block content\nmain\n  block content",
                    "block content\n  section\n    block nested\n      p Default\nappend nested\n  p Added"
                ),
                Is.EqualTo("header\n  section\n    p Default\n    p Added\nmain\n  section\n    p Default\n    p Added\n")
            );
        }

        [Test]
        public static void TryCompose_ShouldUpdateOriginalAndInsertedSameNameTargetsWithLaterOperation()
        {
            Assert.That
            (
                Compose
                (
                    "block content",
                    "block content\n  section\n    block content\n      p Default\nappend content\n  p Added"
                ),
                Is.EqualTo("section\n  p Default\n  p Added\n\np Added\n")
            );
        }

        [TestCase("append")]
        [TestCase("prepend")]
        public static void TryCompose_ShouldDiscardEarlierRepeatedOperationsAfterReplacement(string operation)
        {
            Assert.That
            (
                Compose
                (
                    "block content\n  p Root",
                    $"{operation} content\n  p First\n{operation} content\n  p Second\nblock content\n  p Replacement"
                ),
                Is.EqualTo("p Replacement\n")
            );
        }

        [Test]
        public static void TryCompose_ShouldApplyRepeatedOperationsAcrossInheritanceLayers()
        {
            Assert.That
            (
                Compose
                (
                    "block content\n  p First\nblock content\n  p Second",
                    "prepend content\n  p ChildBefore\nappend content\n  p ChildAfter",
                    "block content\n  p Parent\nappend content\n  p ParentAfter"
                ),
                Is.EqualTo("p ChildBefore\np Parent\np ParentAfter\np ChildAfter\np ChildBefore\np Parent\np ParentAfter\np ChildAfter\n")
            );
        }

        [TestCase("block")]
        [TestCase("append")]
        [TestCase("prepend")]
        public static void TryCompose_ShouldPopulateEveryEmptyTarget(string operation)
        {
            Assert.That
            (
                Compose("block content\nsection\n  block content\nfooter", $"{operation} content\n  p Child"),
                Is.EqualTo("p Child\nsection\n  p Child\nfooter\n")
            );
        }

        [Test]
        public static void TryCompose_ShouldPreserveFollowingTargetsAfterEmptyReplacement()
        {
            Assert.That
            (
                Compose
                (
                    "p Before\nblock first\n  p First\nblock second\n  p Second\np After\n",
                    "block first\nblock prepend second\n"
                ),
                Is.EqualTo("p Before\np Second\np After\n")
            );
        }

        // Nested body boundaries must remain distinct from the following sibling or end of source.
        [TestCase("p After", "p Before\np First\n\np Last\np After")]
        [TestCase("section\n  p After", "p Before\np First\n\np Last\nsection\n  p After")]
        [TestCase("", "p Before\np First\n\np Last")]
        public static void TryCompose_ShouldSeparateNestedBlockBodiesFromFollowingContent(string following, string expected)
        {
            Assert.That
            (
                Compose
                (
                    "p Before\nblock outer\n  block inner\n  block empty\n" + following,
                    "block prepend inner\n  p First\nblock append outer\n  p Last"
                ),
                Is.EqualTo(expected + "\n")
            );
        }
    }
}
