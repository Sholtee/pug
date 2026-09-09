/********************************************************************************
* InheritanceComposerTests.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Exceptions;
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class InheritanceComposerTests
    {
        #region Private
        private static Token[] Tokenize(string text, string documentName = "Root.pug", int indentationWidth = 0)
        {
            using StringReader textReader = new(text);
            using SourceReader source = new(textReader, new SourceDocument(documentName));

            return [.. Lexer.Tokenize(source, indentationWidth)];
        }

        private static string Compose(string root, params string[] layers)
        {
            InheritanceComposer composer = new(0);

            // Layers are supplied in resolution order: the requested template first.
            foreach (string layer in layers)
                composer.AddLayer(Tokenize(layer, "Child.pug"));

            using StringWriter output = new() { NewLine = "\n" };

            new TokenWriter(output).Write(composer.Compose(Tokenize(root)).ToArray());
            return output.ToString();
        }

        private static void AssertSourceError(TestDelegate action, Token declaration, string message)
        {
            SourceException? error = Assert.Throws<SourceException>(action);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error!.Diagnostics[0].Message, Is.EqualTo(message));
                    Assert.That(error.Diagnostics[0].Document, Is.SameAs(declaration.SourceSpan.Document));
                    Assert.That(error.Diagnostics[0].Location, Is.EqualTo(declaration.SourceSpan.Start));
                }
            );
        }
        #endregion

        [Test]
        public static void Compose_ShouldPreserveOrdinaryTokensWithoutBlocks()
        {
            Token[] tokens = Tokenize("main\n  include Partial.pug\nfooter");
            InheritanceComposer composer = new(0);

            Assert.That(composer.Compose(tokens).ToArray(), Is.EqualTo(tokens));
        }

        [Test]
        public static void Compose_ShouldAcceptEmptyTokenMemory()
        {
            InheritanceComposer composer = new(0);

            Assert.That(composer.Compose(ReadOnlyMemory<Token>.Empty).IsEmpty, Is.True);
        }

        [Test]
        public static void AddLayer_ShouldAcceptEmptyTokenMemory()
        {
            Token[] root = Tokenize("p Root");
            InheritanceComposer composer = new(0);
            composer.AddLayer(ReadOnlyMemory<Token>.Empty);

            Assert.That(composer.Compose(root).ToArray(), Is.EqualTo(root));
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

        [TestCase(0)]
        [TestCase(4)]
        public static void Compose_ShouldRebaseNestedIndentationWithoutChangingSourceTokens(int indentationWidth)
        {
            Token[]
                root = Tokenize("main\n  section\n    block content\nfooter", indentationWidth: indentationWidth),
                layer = Tokenize("block content\n  article\n    p Child\n  aside", "Child.pug", indentationWidth);
            IndentationToken[] originalIndentations = [.. layer.OfType<IndentationToken>()];
            InheritanceComposer composer = new(indentationWidth);
            composer.AddLayer(layer);

            Token[] composed = composer.Compose(root).ToArray();
            IndentationToken[] rebased = [.. composed.OfType<IndentationToken>().Where(token => token.SourceSpan.Document == layer[0].SourceSpan.Document)];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(rebased.Select(static token => token.Width), Is.EqualTo(new[] { indentationWidth + 6, indentationWidth + 4 }));
                    Assert.That(rebased[0], Is.EqualTo(originalIndentations[1] with { Width = indentationWidth + 6 }));
                    Assert.That(rebased[1], Is.EqualTo(originalIndentations[2] with { Width = indentationWidth + 4 }));
                    Assert.That(originalIndentations.Select(static token => token.Width), Is.EqualTo(originalIndentations.Select(static token => token.Width)));
                }
            );
        }

        [Test]
        public static void Compose_ShouldPreserveIncludedTokenSourceAfterRebasing()
        {
            Token[] layer = Tokenize("block content\n  include Partial.pug", "Child.pug");
            IncludeToken include = layer.OfType<IncludeToken>().Single();
            InheritanceComposer composer = new(0);
            composer.AddLayer(layer);

            Assert.That(composer.Compose(Tokenize("main\n  block content")).ToArray().OfType<IncludeToken>().Single(), Is.SameAs(include));
        }

        [Test]
        public static void Compose_ShouldRetainOnlyRootEndOfSourceToken()
        {
            Token[] root = Tokenize("block content\n  p Root");
            InheritanceComposer composer = new(0);
            composer.AddLayer(Tokenize("append content\n  p Child", "Child.pug"));
            composer.AddLayer(Tokenize("append content\n  p Parent", "Parent.pug"));

            Assert.That(composer.Compose(root).ToArray().OfType<EosToken>().Single(), Is.SameAs(root[root.Length - 1]));
        }

        [Test]
        public static void Compose_ShouldUseClosingBodyBoundaryForInsertedNewline()
        {
            Token[] root = Tokenize("block content\n  p Body\np After");
            OutdentToken boundary = root.OfType<OutdentToken>().Single();
            InheritanceComposer composer = new(0);

            Assert.That
            (
                composer.Compose(root).ToArray().OfType<NewlineToken>().Single(),
                Is.EqualTo(new NewlineToken { SourceSpan = boundary.SourceSpan })
            );
        }

        [Test]
        public static void Compose_ShouldUseOuterBoundaryAfterNestedReplacementAndEmptyAppend()
        {
            Token[] root = Tokenize("block outer\n  block inner\n    p Root\np After");
            OutdentToken boundary = root.OfType<OutdentToken>().Single(static token => token.Width == 0);
            InheritanceComposer composer = new(0);
            composer.AddLayer(Tokenize("block inner\n  p Child\nappend outer", "Child.pug"));

            Assert.That
            (
                composer.Compose(root).ToArray().OfType<NewlineToken>().Single(),
                Is.EqualTo(new NewlineToken { SourceSpan = boundary.SourceSpan })
            );
        }

        [TestCase("block content\n  p Body")]
        [TestCase("main\n  block content\n    p Body\nfooter")]
        [TestCase("block content\n  article\n    p Body\nfooter")]
        public static void Compose_ShouldNotInsertNewlineAtExistingLayoutOrEndOfSourceBoundary(string root)
        {
            InheritanceComposer composer = new(0);

            Assert.That(composer.Compose(Tokenize(root)).ToArray().OfType<NewlineToken>(), Is.Empty);
        }

        [TestCase("missing")]
        [TestCase("Content")]
        public static void Compose_ShouldReportUnknownBlockAtLayerDeclaration(string name)
        {
            Token[] layer = Tokenize($"block {name}\n  p Child", "Child.pug");
            InheritanceComposer composer = new(0);
            composer.AddLayer(layer);

            AssertSourceError
            (
                () => composer.Compose(Tokenize("block content")),
                layer[0],
                string.Format(Resources.Culture, Resources.TemplateTokenReader_UnknownBlock, name)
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
            Token[] root = Tokenize(source);
            InheritanceComposer composer = new(0);

            AssertSourceError
            (
                () => composer.Compose(root),
                root.OfType<BlockToken>().Last(),
                string.Format(Resources.Culture, Resources.TemplateTokenReader_DuplicateBlock, "duplicate")
            );
        }

        [TestCase("block")]
        [TestCase("append")]
        [TestCase("prepend")]
        public static void AddLayer_ShouldReportDuplicateOperationAtSecondDeclaration(string operation)
        {
            Token[] layer = Tokenize($"block content\n  p First\n{operation} content\n  p Second", "Child.pug");
            InheritanceComposer composer = new(0);

            AssertSourceError
            (
                () => composer.AddLayer(layer),
                layer.OfType<BlockToken>().Last(),
                string.Format(Resources.Culture, Resources.TemplateTokenReader_DuplicateOperation, "content")
            );
        }

        [Test]
        public static void Compose_ShouldRejectNestedBlockRemovedByEarlierOperation()
        {
            Token[] layer = Tokenize("block outer\n  p Replacement\nblock inner\n  p Child", "Child.pug");
            InheritanceComposer composer = new(0);
            composer.AddLayer(layer);

            AssertSourceError
            (
                () => composer.Compose(Tokenize("block outer\n  block inner\n    p Root")),
                layer.OfType<BlockToken>().Last(),
                string.Format(Resources.Culture, Resources.TemplateTokenReader_UnknownBlock, "inner")
            );
        }

        [Test]
        public static void Compose_ShouldRejectOperationBeforeItsTargetIsIntroduced()
        {
            Token[] layer = Tokenize("block added\n  p Child\nblock content\n  block added", "Child.pug");
            InheritanceComposer composer = new(0);
            composer.AddLayer(layer);

            AssertSourceError
            (
                () => composer.Compose(Tokenize("block content")),
                layer[0],
                string.Format(Resources.Culture, Resources.TemplateTokenReader_UnknownBlock, "added")
            );
        }

        [TestCase("append")]
        [TestCase("prepend")]
        public static void Compose_ShouldRejectDuplicateNestedBlocksIntroducedByAnOperation(string operation)
        {
            Token[]
                root = Tokenize("block content\n  block nested\n    p Root"),
                layer = Tokenize($"{operation} content\n  block nested\n    p Child", "Child.pug");
            BlockToken duplicate = (operation == "append" ? layer : root).OfType<BlockToken>().Last();
            InheritanceComposer composer = new(0);
            composer.AddLayer(layer);

            AssertSourceError
            (
                () => composer.Compose(root),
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
            Token[] layer = Tokenize(source, "Child.pug");
            InheritanceComposer composer = new(0);
            composer.AddLayer(layer);

            AssertSourceError
            (
                () => composer.Compose(Tokenize("block content")),
                layer.OfType<BlockToken>().Last(),
                string.Format(Resources.Culture, Resources.TemplateTokenReader_DuplicateBlock, "duplicate")
            );
        }

        [TestCase("extends Other.pug")]
        [TestCase("p Before\nextends Other.pug")]
        public static void Compose_ShouldRejectExtendsDirectiveInBody(string source)
        {
            Token[] tokens = Tokenize(source);
            ExtendsToken declaration = tokens.OfType<ExtendsToken>().Single();
            InheritanceComposer composer = new(0);

            AssertSourceError(() => composer.Compose(tokens), declaration, Resources.TemplateTokenReader_InvalidExtends);
        }

        [TestCase("extends Other.pug")]
        [TestCase("p Before\nextends Other.pug")]
        public static void AddLayer_ShouldRejectExtendsDirectiveInBody(string source)
        {
            Token[] tokens = Tokenize(source, "Child.pug");
            ExtendsToken declaration = tokens.OfType<ExtendsToken>().Single();
            InheritanceComposer composer = new(0);

            AssertSourceError(() => composer.AddLayer(tokens), declaration, Resources.TemplateTokenReader_InvalidExtends);
        }
    }
}
