/********************************************************************************
* BodyIndexerTests.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Immutable;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class BodyIndexerTests
    {
        private static TokenizedTemplate CreateTemplate(string text)
        {
            using SourceReader source = new(new StringReader(text));
            return TokenizedTemplate.Create(source, new DiagnosticBag(), null, default);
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

        [Test]
        public static void Add_ShouldCloseNestedBlocksAtTheirMatchingOutdent()
        {
            TokenizedTemplate owner = CreateTemplate("block outer\n  block inner\n    p Body\n  p Sibling\np After");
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

        [Test]
        public static void IsStable_ShouldTrackTopLevelIndentationTransitions()
        {
            BodyIndexer indexer = new(CreateTemplate(""));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(indexer.IsStable, Is.True);
                    indexer.Add(new IndentToken { SourceSpan = default, Width = 2 }, 0);
                    Assert.That(indexer.IsStable, Is.False);
                    indexer.Add(new NewlineToken { SourceSpan = default }, 1);
                    Assert.That(indexer.IsStable, Is.False);
                    indexer.Add(new OutdentToken { SourceSpan = default, Width = 0 }, 2);
                    Assert.That(indexer.IsStable, Is.True);
                }
            );
        }

        [Test]
        public static void ResetPreamble_ShouldDiscardTriviaBoundariesAndRestoreTopLevelScope()
        {
            TokenizedTemplate owner = CreateTemplate("\n//- Comment\nmixin top()\n  p Body");
            BodyIndexer indexer = new(owner);
            indexer.Add(owner.Tokens[0], 0);
            indexer.Add(owner.Tokens.OfType<SilentCommentToken>().Single(), 1);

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
            const string c_prefix = "include First.pug\nblock first\n  p Body\nmixin first()\n  p Mixin\n";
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
