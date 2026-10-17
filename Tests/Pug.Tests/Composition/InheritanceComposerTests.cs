/********************************************************************************
* InheritanceComposerTests.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;
using System.Threading;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class InheritanceComposerTests
    {
        #region Private
        private static TokenizedTemplate Tokenize(string text, string documentName = "Root.pug")
        {
            using StringReader textReader = new(text);
            using SourceReader source = new(textReader, new SourceDocument(documentName));

            return TokenizedTemplate.Create(source, new DiagnosticBag(), null, CancellationToken.None);
        }

        private static string Compose(string root, params string[] layers)
        {
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);

            // Layers are supplied in resolution order: the requested template first.
            foreach (string layer in layers)
                composer.AddLayer(Tokenize(layer, "Child.pug"));

            using StringWriter output = new() { NewLine = "\n" };

            new TokenWriter(output).Write(composer.Compose(Tokenize(root)).GetBody());
            Assert.That(diagnostics.HasErrors, Is.False);
            return output.ToString();
        }

        private static void AssertSourceError(TestDelegate action, DiagnosticBag diagnostics, Token declaration, string message)
        {
            action();
            SourceDiagnostic error = diagnostics.ToReadOnlyList().Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(message));
                    Assert.That(error.Origin, Is.EqualTo(SourceDiagnosticOrigin.Composition));
                    Assert.That(error.Document, Is.SameAs(declaration.SourceSpan.Document));
                    Assert.That(error.Location, Is.EqualTo(declaration.SourceSpan.Start));
                }
            );
        }
        #endregion

        [Test]
        public static void Compose_ShouldPreserveOrdinaryTokensWithoutBlocks()
        {
            TokenizedTemplate tokens = Tokenize("main\n  include Partial.pug\nfooter");
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);

            Assert.That(composer.Compose(tokens).GetBody(), Is.EqualTo(tokens.GetBody()));
        }

        [Test]
        public static void Compose_ShouldAcceptEmptyTemplate()
        {
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);

            Assert.That(composer.Compose(Tokenize("")).GetBody().Single(), Is.TypeOf<EosToken>());
        }

        [Test]
        public static void AddLayer_ShouldAcceptEmptyTemplate()
        {
            TokenizedTemplate root = Tokenize("p Root");
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer(Tokenize(""));

            Assert.That(composer.Compose(root).GetBody(), Is.EqualTo(root.GetBody()));
        }

        [Test]
        public static void Compose_ShouldEmitDefaultBodiesWithoutBlockDeclarations()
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
        public static void Compose_ShouldRemoveEmptyBlocksWithoutConsumingSiblings(string root, string expected) =>
            Assert.That(Compose(root), Is.EqualTo(expected));

        [TestCase("block", "p Child\n")]
        [TestCase("append", "p Default\np Child\n")]
        [TestCase("prepend", "p Child\np Default\n")]
        public static void Compose_ShouldApplyBlockOperationMode(string operation, string expected) =>
            Assert.That(Compose("block content\n  p Default", $"{operation} content\n  p Child"), Is.EqualTo(expected));

        [TestCase("block", "p Before\np After\n")]
        [TestCase("append", "p Before\np Default\np After\n")]
        [TestCase("prepend", "p Before\np Default\np After\n")]
        public static void Compose_ShouldApplyEmptyBlockOperations(string operation, string expected) =>
            Assert.That(Compose("p Before\nblock content\n  p Default\np After", $"{operation} content"), Is.EqualTo(expected));

        [TestCase("block")]
        [TestCase("append")]
        [TestCase("prepend")]
        public static void Compose_ShouldPopulateAnEmptyRootBlock(string operation) =>
            Assert.That(Compose("block content", $"{operation} content\n  p Child"), Is.EqualTo("p Child\n"));

        [TestCase("append", "p Root\np Parent\np Child\n")]
        [TestCase("prepend", "p Child\np Parent\np Root\n")]
        public static void Compose_ShouldApplyParentLayerBeforeChildLayer(string operation, string expected)
        {
            Assert.That
            (
                Compose("block content\n  p Root", $"{operation} content\n  p Child", $"{operation} content\n  p Parent"),
                Is.EqualTo(expected)
            );
        }

        [Test]
        public static void Compose_ShouldDiscardEarlierAppendsAndPrependsWhenReplaced()
        {
            Assert.That
            (
                Compose("block content\n  p Root", "block content\n  p Child", "prepend content\n  p Parent", "append content\n  p Ancestor"),
                Is.EqualTo("p Child\n")
            );
        }

        [Test]
        public static void Compose_ShouldKeepRootBlockOrderWhenLayerOperationsAreReversed()
        {
            Assert.That
            (
                Compose("block first\n  p First\nblock second\n  p Second", "block second\n  p Two\nblock first\n  p One"),
                Is.EqualTo("p One\np Two\n")
            );
        }

        [Test]
        public static void AddLayer_ShouldIgnoreOrdinaryContentAndBlocksInsideOrdinaryIndentation()
        {
            Assert.That
            (
                Compose("block content\n  p Root", "div\n  block ignored\n    p Ignored\nblock content\n  p Child\np Ignored"),
                Is.EqualTo("p Child\n")
            );
        }

        [Test]
        public static void Compose_ShouldOverrideNestedRootBlocks()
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
        public static void Compose_ShouldAllowChildToOverrideNestedBlocksIntroducedByParent(string operation)
        {
            Assert.That
            (
                Compose("block content", "block added\n  p Child", $"{operation} content\n  section\n    block added\n      p Parent"),
                Is.EqualTo("section\n  p Child\n")
            );
        }

        [TestCase("prepend", "block outer\n  block inner", "block inner\n  p Child", "p Parent\np Child\n")]
        [TestCase("append", "block outer\n  block inner", "block inner\n  p Child", "p Child\np Parent\n")]
        [TestCase("prepend", "block outer\n  block inner\n    p Root", "block inner", "p Parent\n\n")]
        [TestCase("append", "block outer\n  block inner\n    p Root", "block inner", "\np Parent\n")]
        public static void Compose_ShouldRetainInsertedSeparatorsAfterLaterNestedReplacement(string operation, string root, string child, string expected)
        {
            Assert.That(Compose(root, child, $"{operation} outer\n  p Parent"), Is.EqualTo(expected));
        }

        [Test]
        public static void Compose_ShouldMakeIntroducedBlocksAvailableToLaterOperationsInTheSameLayer()
        {
            Assert.That
            (
                Compose("block content", "block content\n  block added\n    p Default\nblock added\n  p Child"),
                Is.EqualTo("p Child\n")
            );
        }

        [Test]
        public static void Compose_ShouldAllowReplacementToReuseRemovedNestedBlockNames()
        {
            Assert.That
            (
                Compose("block content\n  block nested\n    p Root", "block content\n  block nested\n    p Child"),
                Is.EqualTo("p Child\n")
            );
        }

        [Test]
        public static void Compose_ShouldRebaseNestedIndentationWithoutChangingSourceTokens()
        {
            TokenizedTemplate
                root = Tokenize("main\n  section\n    block content\nfooter"),
                layer = Tokenize("block content\n  article\n    p Child\n  aside", "Child.pug");
            IndentationToken[] originalIndentations = [.. layer.GetBody().OfType<IndentationToken>()];
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer(layer);

            IndentationToken[] rebased = [.. composer.Compose(root).GetBody().OfType<IndentationToken>().Where(token => token.SourceSpan.Document == layer.Blocks[0].Declaration.SourceSpan.Document)];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(rebased.Select(static token => token.Width), Is.EqualTo((int[]) [6, 4]));
                    Assert.That(rebased[0], Is.EqualTo(originalIndentations[0] with { Width = 6 }));
                    Assert.That(rebased[1], Is.EqualTo(originalIndentations[1] with { Width = 4 }));
                    Assert.That(layer.GetBody().OfType<IndentationToken>(), Is.EqualTo(originalIndentations));
                }
            );
        }

        [Test]
        public static void Compose_ShouldPreserveIncludedTokenSourceAfterRebasing()
        {
            TokenizedTemplate layer = Tokenize("block content\n  include Partial.pug", "Child.pug");
            IncludeToken include = (IncludeToken) layer.Includes.Single().Declaration;
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer(layer);

            Assert.That(composer.Compose(Tokenize("main\n  block content")).GetBody().OfType<IncludeToken>().Single(), Is.SameAs(include));
        }

        [Test]
        public static void Compose_ShouldRetainOnlyRootEndOfSourceToken()
        {
            TokenizedTemplate root = Tokenize("block content\n  p Root");
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer(Tokenize("append content\n  p Child", "Child.pug"));
            composer.AddLayer(Tokenize("append content\n  p Parent", "Parent.pug"));

            Assert.That(composer.Compose(root).GetBody().OfType<EosToken>().Single(), Is.SameAs(root.GetBody()[^1]));
        }

        [Test]
        public static void Compose_ShouldUseClosingBodyBoundaryForInsertedNewline()
        {
            TokenizedTemplate root = Tokenize("block content\n  p Body\np After");
            using SourceReader source = new(new StringReader("block content\n  p Body\np After"), root.Blocks[0].Declaration.SourceSpan.Document);
            OutdentToken boundary = Lexer.Tokenize(source, new DiagnosticBag()).OfType<OutdentToken>().Single();
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);

            Assert.That
            (
                composer.Compose(root).GetBody().OfType<NewlineToken>().Single(),
                Is.EqualTo(new NewlineToken { SourceSpan = boundary.SourceSpan })
            );
        }

        [Test]
        public static void Compose_ShouldUseOuterBoundaryAfterNestedReplacementAndEmptyAppend()
        {
            TokenizedTemplate root = Tokenize("block outer\n  block inner\n    p Root\np After");
            using SourceReader source = new(new StringReader("block outer\n  block inner\n    p Root\np After"), root.Blocks[0].Declaration.SourceSpan.Document);
            OutdentToken boundary = Lexer.Tokenize(source, new DiagnosticBag()).OfType<OutdentToken>().Single(static token => token.Width == 0);
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer(Tokenize("block inner\n  p Child\nappend outer", "Child.pug"));

            Assert.That
            (
                composer.Compose(root).GetBody().OfType<NewlineToken>().Single(),
                Is.EqualTo(new NewlineToken { SourceSpan = boundary.SourceSpan })
            );
        }

        [TestCase("block content\n  p Body")]
        [TestCase("main\n  block content\n    p Body\nfooter")]
        [TestCase("block content\n  article\n    p Body\nfooter")]
        public static void Compose_ShouldNotInsertNewlineAtExistingLayoutOrEndOfSourceBoundary(string root)
        {
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);

            Assert.That(composer.Compose(Tokenize(root)).GetBody().OfType<NewlineToken>(), Is.Empty);
        }

        [TestCase("missing")]
        [TestCase("Content")]
        public static void Compose_ShouldReportUnknownBlockAtLayerDeclaration(string name)
        {
            TokenizedTemplate layer = Tokenize($"block {name}\n  p Child", "Child.pug");
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer(layer);

            AssertSourceError
            (
                () => composer.Compose(Tokenize("block content")),
                diagnostics,
                layer.Blocks[0].Declaration,
                string.Format(Resources.Culture, Resources.TemplateTokenReader_UnknownBlock, name)
            );
        }

        [Test]
        public static void Compose_ShouldReportUnknownBlocksAfterReplacingOpaqueContent()
        {
            TokenizedTemplate
                root = Tokenize("block content\n  ?"),
                layer = Tokenize("block hidden\n  p Ignored\nblock content\n  p Valid\nblock missing\n  p Child", "Child.pug");
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer(layer);

            Assert.That(root.HasOpaqueContent, Is.True);

            AssertSourceError
            (
                () => composer.Compose(root),
                diagnostics,
                layer.Blocks[^1].Declaration,
                string.Format(Resources.Culture, Resources.TemplateTokenReader_UnknownBlock, "missing")
            );
        }

        [Test]
        public static void Compose_ShouldTreatBlockNamesAsCaseSensitive()
        {
            Assert.That
            (
                Compose("block content\n  p Lower\nblock Content\n  p Upper", "block Content\n  p Child"),
                Is.EqualTo("p Lower\np Child\n")
            );
        }

        [TestCase("block duplicate\nblock duplicate")]
        [TestCase("block duplicate\n  block duplicate")]
        public static void Compose_ShouldReportDuplicateRootBlockAtSecondDeclaration(string source)
        {
            TokenizedTemplate root = Tokenize(source);
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);

            AssertSourceError
            (
                () => composer.Compose(root),
                diagnostics,
                root.Blocks[^1].Declaration,
                string.Format(Resources.Culture, Resources.TemplateTokenReader_DuplicateBlock, "duplicate")
            );
        }

        [TestCase("block")]
        [TestCase("append")]
        [TestCase("prepend")]
        public static void AddLayer_ShouldReportDuplicateOperationAtSecondDeclaration(string operation)
        {
            TokenizedTemplate layer = Tokenize($"block content\n  p First\n{operation} content\n  p Second", "Child.pug");
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);

            AssertSourceError
            (
                () => composer.AddLayer(layer),
                diagnostics,
                layer.Blocks[^1].Declaration,
                string.Format(Resources.Culture, Resources.TemplateTokenReader_DuplicateOperation, "content")
            );
        }

        [Test]
        public static void Compose_ShouldRejectNestedBlockRemovedByEarlierOperation()
        {
            TokenizedTemplate layer = Tokenize("block outer\n  p Replacement\nblock inner\n  p Child", "Child.pug");
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer(layer);

            AssertSourceError
            (
                () => composer.Compose(Tokenize("block outer\n  block inner\n    p Root")),
                diagnostics,
                layer.Blocks[^1].Declaration,
                string.Format(Resources.Culture, Resources.TemplateTokenReader_UnknownBlock, "inner")
            );
        }

        [Test]
        public static void Compose_ShouldRejectOperationBeforeItsTargetIsIntroduced()
        {
            TokenizedTemplate layer = Tokenize("block added\n  p Child\nblock content\n  block added", "Child.pug");
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer(layer);

            AssertSourceError
            (
                () => composer.Compose(Tokenize("block content")),
                diagnostics,
                layer.Blocks[0].Declaration,
                string.Format(Resources.Culture, Resources.TemplateTokenReader_UnknownBlock, "added")
            );
        }

        [TestCase("append")]
        [TestCase("prepend")]
        public static void Compose_ShouldRejectDuplicateNestedBlocksIntroducedByAnOperation(string operation)
        {
            TokenizedTemplate
                root = Tokenize("block content\n  block nested\n    p Root"),
                layer = Tokenize($"{operation} content\n  block nested\n    p Child", "Child.pug");
            BlockToken duplicate = (operation == "append" ? layer : root).Blocks[^1].Declaration;
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer(layer);

            AssertSourceError
            (
                () => composer.Compose(root),
                diagnostics,
                duplicate,
                string.Format(Resources.Culture, Resources.TemplateTokenReader_DuplicateBlock, "nested")
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Compose_ShouldRejectDuplicateBlockNamesWithinReplacementBody(bool nested)
        {
            string source = nested
                ? "block content\n  block duplicate\n    block duplicate"
                : "block content\n  block duplicate\n  block duplicate";
            TokenizedTemplate layer = Tokenize(source, "Child.pug");
            DiagnosticBag diagnostics = new();
            InheritanceComposer composer = new(diagnostics);
            composer.AddLayer(layer);

            AssertSourceError
            (
                () => composer.Compose(Tokenize("block content")),
                diagnostics,
                layer.Blocks[^1].Declaration,
                string.Format(Resources.Culture, Resources.TemplateTokenReader_DuplicateBlock, "duplicate")
            );
        }
    }
}
