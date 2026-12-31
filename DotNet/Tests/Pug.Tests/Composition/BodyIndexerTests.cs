/********************************************************************************
* BodyIndexerTests.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Immutable;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;
    using TestUtilities;

    [TestFixture]
    internal sealed class BodyIndexerTests
    {
        private static TokenizedTemplate CreateTemplate(string text)
        {
            using SourceReader source = new(new StringReader(text));
            return new TokenizedTemplate
            (
                source,
                new DiagnosticBag(),
                TestLexer.Default,
                default
            );
        }

        [TestCase("include")]
        [TestCase("include:markdown")]
        public static void Add_ShouldIndexIncludesAtTheirEnclosingIndentation(string directive)
        {
            TokenizedTemplate owner = CreateTemplate($"{directive} First.pug\nsection\n  {directive} Second.pug\n  div\n    {directive} Third.pug");
            BodyIndexer indexer = new(owner);
            for (int index = 0; index < owner.Tokens.Count; index++)
                indexer.Add(owner.Tokens[index], index);

            ImmutableArray<IncludeSlot> includes = indexer.Build().Includes;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(includes.Select(slot => owner.Tokens[slot.StartIndex].GetType()), Has.All.EqualTo(directive == "include" ? typeof(IncludeToken) : typeof(FilteredIncludeToken)));
                    Assert.That(includes.Select(static slot => slot.IndentationWidth), Is.EqualTo(new[] { 0, 2, 4 }));
                    Assert.That(includes.Select(static slot => slot.Owner), Has.All.SameAs(owner));
                    Assert.That(includes.Select(slot => owner.Tokens[slot.Index]), Is.EqualTo(includes.Select(static slot => slot.Declaration.Token)));
                }
            );
        }

        [TestCase("")]
        [TestCase("\n\n")]
        public static void Add_ShouldCloseNestedBlocksAtTheirMatchingOutdent(string gap)
        {
            TokenizedTemplate owner = CreateTemplate($"block outer\n{gap}  block inner\n{gap}    p Body\n  p Sibling\np After");
            BodyIndexer indexer = new(owner);
            for (int index = 0; index < owner.Tokens.Count; index++)
                indexer.Add(owner.Tokens[index], index);

            ImmutableArray<BlockSlot> blocks = indexer.Build().Blocks;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(blocks.Select(static slot => slot.Declaration.Value), Is.EqualTo(new[] { "outer", "inner" }));
                    Assert.That(((OutdentToken) owner.Tokens[blocks[0].EndIndex - 1]).Width, Is.Zero);
                    Assert.That(((OutdentToken) owner.Tokens[blocks[1].EndIndex - 1]).Width, Is.EqualTo(2));
                    Assert.That(blocks[1].EndIndex, Is.LessThan(blocks[0].EndIndex));
                    Assert.That(owner.Tokens[blocks[0].BodyStartIndex], Is.TypeOf<BlockToken>());
                    Assert.That(owner.Tokens[blocks[1].BodyStartIndex], Is.TypeOf<TagToken>());
                    Assert.That(blocks.Select(static slot => slot.BodyIndentationWidth), Is.EqualTo(new[] { 2, 4 }));
                }
            );
        }

        [Test]
        public static void Add_ShouldExcludeNestedMixinsFromTopLevelSlots()
        {
            TokenizedTemplate owner = CreateTemplate("mixin top()\n  mixin nested()\n    p Nested");
            BodyIndexer indexer = new(owner);
            for (int index = 0; index < owner.Tokens.Count; index++)
                indexer.Add(owner.Tokens[index], index);

            Assert.That(indexer.Build().TopLevelMixins.Select(static slot => slot.Declaration.Name), Is.EqualTo(new[] { "top" }));
        }

        [Test]
        public static void Add_ShouldExcludeColonExpandedMixinsFromTopLevelSlots()
        {
            TokenizedTemplate owner = CreateTemplate("div: mixin inline()\n  p Inline");
            BodyIndexer indexer = new(owner);
            for (int index = 0; index < owner.Tokens.Count; index++)
                indexer.Add(owner.Tokens[index], index);

            Assert.That(indexer.Build().TopLevelMixins, Is.Empty);
        }

        [TestCase("else")]
        [TestCase("//- note\nelse")]
        [TestCase("//- note\nelse if ok")]
        public static void Add_ShouldKeepSameLevelBranchInMixinUntilNextStatement(string branch)
        {
            TokenizedTemplate owner = CreateTemplate($"mixin panel(): p\n  b Body\n{branch}: p Outside\ninclude Next.pug");

            Assert.That(owner.TopLevelMixins.Single().EndIndex, Is.EqualTo(owner.Includes.Single().Index));
        }

        [Test]
        public static void Add_ShouldEndMixinBeforeRenderedComment()
        {
            TokenizedTemplate owner = CreateTemplate("mixin panel(): if ok: p Body\n// Visible\nelse: p Outside");

            Assert.That(owner.Tokens[owner.TopLevelMixins.Single().EndIndex], Is.TypeOf<CommentToken>());
        }

        [TestCase(0, true)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(4, true)]
        public static void IsStable_ShouldIdentifyTopLevelBoundaries(int prefixLength, bool expected)
        {
            TokenizedTemplate owner = CreateTemplate("section\n  p\nfooter");
            BodyIndexer indexer = new(owner);

            for (int index = 0; index < prefixLength; index++)
                indexer.Add(owner.Tokens[index], index);

            Assert.That(indexer.IsStable, Is.EqualTo(expected));
        }

        // Blank lines leave the declaration open until the indexer can identify its body.
        [Test]
        public static void IsStable_ShouldRemainFalseBeforeBlankSeparatedBody([Values("block content", "mixin panel()")] string declaration, [Values(1, 2, 3)] int prefixLength)
        {
            TokenizedTemplate owner = CreateTemplate($"{declaration}\n\n\n  p Body\np After");
            BodyIndexer indexer = new(owner);

            for (int index = 0; index < prefixLength; index++)
                indexer.Add(owner.Tokens[index], index);

            Assert.That(indexer.IsStable, Is.False);
        }

        [TestCase("p Sibling\n  span Child")]
        [TestCase("block sibling\n  p Child")]
        [TestCase("")]
        public static void Add_ShouldKeepBodylessBlockSeparateAfterBlankLines(string following)
        {
            TokenizedTemplate owner = CreateTemplate("block empty\n\n" + following);
            BodyIndexer indexer = new(owner);
            for (int index = 0; index < owner.Tokens.Count; index++)
                indexer.Add(owner.Tokens[index], index);

            BlockSlot block = indexer.Build().Blocks[0];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(block.EndIndex, Is.EqualTo(block.StartIndex + 1));
                    Assert.That(block.BodyStartIndex, Is.EqualTo(block.EndIndex));
                    Assert.That(block.BodyEndIndex, Is.EqualTo(block.EndIndex));
                }
            );
        }

        [Test]
        public static void ResetPreamble_ShouldDiscardTriviaBoundariesAndRestoreTopLevelScope()
        {
            TokenizedTemplate owner = CreateTemplate("\n//- Comment\nmixin top()\n  p Body");
            BodyIndexer indexer = new(owner);
            indexer.Add(owner.Tokens[0], 0);
            indexer.Add(owner.Tokens.OfType<CommentToken>().Single(), 1);

            Assert.That(indexer.IsStable, Is.False);

            indexer.ResetPreamble();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(indexer.IsStable, Is.True);
                    Assert.That(indexer.Build().Boundaries, Is.EqualTo(new[] { 0 }));
                }
            );
        }

        [Test]
        public static void CopyPrefix_ShouldRetainOnlyCompletedSlotsAndRebindTheirOwner()
        {
            const string c_prefix = "include First.pug\nmixin first()\n  p Mixin\nblock first\n  p Body\n";
            TokenizedTemplate
                source = CreateTemplate(c_prefix + "include Last.pug\nblock last\n  p Body\nmixin last()\n  p Mixin"),
                owner = CreateTemplate(c_prefix);
            BodyIndexer indexer = new(owner);

            indexer.CopyPrefix(source, source.Includes[1].Index, default);
            (ImmutableArray<IncludeSlot> Includes, ImmutableArray<BlockSlot> Blocks, ImmutableArray<MixinSlot> TopLevelMixins, ImmutableArray<int> Boundaries) = indexer.Build();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Includes.Select(static slot => (slot.StartIndex, slot.Index)), Is.EqualTo(owner.Includes.Select(static slot => (slot.StartIndex, slot.Index))));
                    Assert.That(Blocks.Select(static slot => slot.Declaration.Value), Is.EqualTo(new[] { "first" }));
                    Assert.That(TopLevelMixins.Select(static slot => slot.Declaration.Name), Is.EqualTo(new[] { "first" }));
                    Assert.That(Includes.Select(static slot => slot.Owner), Has.All.SameAs(owner));
                    Assert.That(Blocks.Select(static slot => slot.Owner), Has.All.SameAs(owner));
                    Assert.That(TopLevelMixins.Select(static slot => slot.Owner), Has.All.SameAs(owner));
                }
            );
        }

        [TestCase("")]
        [TestCase("p Added\n")]
        public static void CopySuffix_ShouldMatchFreshIndexRangesAndRebindTheirOwner(string prefix)
        {
            const string c_suffix = "include Last.pug\nblock last\n  p Body\nmixin last()\n  p Mixin";
            TokenizedTemplate
                source = CreateTemplate("p Removed\np Also removed\n" + c_suffix),
                owner = CreateTemplate(prefix + c_suffix);
            BodyIndexer indexer = new(owner);
            int suffixStart = source.Includes.Single().Index;
            for (int index = 0; index < owner.Includes.Single().Index; index++)
                indexer.Add(owner.Tokens[index], index);

            indexer.CopySuffix(source, suffixStart, owner.Tokens.Count - source.Tokens.Count, default);
            (ImmutableArray<IncludeSlot> Includes, ImmutableArray<BlockSlot> Blocks, ImmutableArray<MixinSlot> TopLevelMixins, ImmutableArray<int> Boundaries) = indexer.Build();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Includes.Select(static slot => (slot.StartIndex, slot.Index)), Is.EqualTo(owner.Includes.Select(static slot => (slot.StartIndex, slot.Index))));
                    Assert.That(Blocks.Select(static slot => (slot.StartIndex, slot.EndIndex)), Is.EqualTo(owner.Blocks.Select(static slot => (slot.StartIndex, slot.EndIndex))));
                    Assert.That(TopLevelMixins.Select(static slot => (slot.StartIndex, slot.EndIndex)), Is.EqualTo(owner.TopLevelMixins.Select(static slot => (slot.StartIndex, slot.EndIndex))));
                    Assert.That(Includes.Select(static slot => slot.Owner), Has.All.SameAs(owner));
                    Assert.That(Blocks.Select(static slot => slot.Owner), Has.All.SameAs(owner));
                    Assert.That(TopLevelMixins.Select(static slot => slot.Owner), Has.All.SameAs(owner));
                    Assert.That(Boundaries, Is.EqualTo(owner.IndexBoundaries));
                }
            );
        }
    }
}
