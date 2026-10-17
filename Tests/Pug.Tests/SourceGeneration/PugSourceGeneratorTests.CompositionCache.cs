/********************************************************************************
* PugSourceGeneratorTests.CompositionCache.cs                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Moq;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using Lexer;

    internal sealed partial class PugSourceGeneratorTests
    {
        #region Private
        private static readonly string[] s_fragmentCacheEntries = ["Entry.pug", "Other.pug"];

        // Supply the checksum up front so fingerprinting does not contribute to the read count.
        private sealed class CountingSourceText(SourceText source) : SourceText(source.GetChecksum(), source.ChecksumAlgorithm)
        {
            public int CharactersRead { get; private set; }

            public override Encoding? Encoding => source.Encoding;

            public override int Length => source.Length;

            public override char this[int position]
            {
                get
                {
                    CharactersRead++;
                    return source[position];
                }
            }

            public override void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count)
            {
                CharactersRead += count;
                source.CopyTo(sourceIndex, destination, destinationIndex, count);
            }
        }

        private static AdditionalText CreateCountingFile(string fileName, string content, out CountingSourceText text)
        {
            CountingSourceText source = new(SourceText.From(content, Encoding.UTF8));
            Mock<AdditionalText> file = new(MockBehavior.Strict);
            file.SetupGet(file => file.Path).Returns(VirtualPath(fileName));
            file.Setup(file => file.GetText(It.IsAny<CancellationToken>())).Returns(source);
            text = source;
            return file.Object;
        }

        private static ImmutableArray<AdditionalText> CreateInheritedFragmentInputs(out CountingSourceText fragmentText, out CountingSourceText layoutText) =>
        [
            new MemoryAdditionalText(VirtualPath("Entry.pug"), "include Shared.pug"),
            new MemoryAdditionalText(VirtualPath("Other.pug"), "include Shared.pug"),
            CreateCountingFile("Shared.pug", "extends Layout.pug\nblock content\n  span FragmentBefore", out fragmentText),
            CreateCountingFile("Layout.pug", "main.LayoutBefore\n  block content", out layoutText)
        ];
        #endregion

        [TestCase("include Shared.pug\ninclude Shared.pug", TestName = "PugSourceGenerator_RepeatedIncludeShouldReadPartialOnlyOnce")]
        [TestCase("include First.pug\ninclude Second.pug", TestName = "PugSourceGenerator_TransitiveIncludesShouldReadPartialOnlyOnce")]
        public static void PugSourceGenerator_PartialCachingTest(string entrySource)
        {
            AdditionalText partial = CreateCountingFile("Shared.pug", "span Shared", out CountingSourceText text);

            GeneratorDriver driver = Run
            (
                CreateTrackedDriver
                (
                    [
                        new MemoryAdditionalText(VirtualPath("Entry.pug"), entrySource),
                        new MemoryAdditionalText(VirtualPath("First.pug"), "include Shared.pug"),
                        new MemoryAdditionalText(VirtualPath("Second.pug"), "include Shared.pug"),
                        partial
                    ]
                ),
                CreateCompilation(c_entryDeclaration)
            );
            TemplateGeneration generation = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(generation.Template!.Tokens!.OfType<TagToken>().Select(static tag => tag.Value), Is.EqualTo((string[]) ["span", "span"]));
                    Assert.That(text.CharactersRead, Is.EqualTo(text.Length));
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_SharedInheritedFragmentShouldReadEachDependencyOnlyOnce()
        {
            ImmutableArray<AdditionalText> files = CreateInheritedFragmentInputs(out CountingSourceText fragmentText, out CountingSourceText layoutText);
            GeneratorDriver driver = Run(CreateTrackedDriver(files), CreateCompilation(c_entryDeclaration + "\n" + c_otherDeclaration));

            Assert.Multiple
            (
                () =>
                {
                    foreach (string entry in s_fragmentCacheEntries)
                    {
                        TemplateGeneration generation = AssertLowering(driver, entry, IncrementalStepRunReason.New);
                        Assert.That(generation.Template!.Tokens!.OfType<TagToken>().Select(static tag => tag.Value), Is.EqualTo((string[]) ["main", "span"]), entry);
                    }

                    Assert.That(fragmentText.CharactersRead, Is.EqualTo(fragmentText.Length), "Shared fragment");
                    Assert.That(layoutText.CharactersRead, Is.EqualTo(layoutText.Length), "Inherited layout");
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_SharedFragmentEditShouldUseFreshCompositionCache()
        {
            ImmutableArray<AdditionalText> files = CreateInheritedFragmentInputs(out CountingSourceText fragmentText, out CountingSourceText layoutText);
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration + "\n" + c_otherDeclaration);
            GeneratorDriver driver = Run(CreateTrackedDriver(files), compilation);
            AdditionalText
                original = files.Single(file => file.Path == VirtualPath("Shared.pug")),
                replacement = CreateCountingFile
                (
                    "Shared.pug",
                    "extends Layout.pug\nblock content\n  strong FragmentAfter",
                    out CountingSourceText replacementText
                );

            driver = Run(driver.ReplaceAdditionalText(original, replacement), compilation);

            Assert.Multiple
            (
                () =>
                {
                    foreach (string entry in s_fragmentCacheEntries)
                    {
                        TemplateGeneration generation = AssertLowering(driver, entry, IncrementalStepRunReason.Modified);
                        Assert.That
                        (
                            GeneratedSources(driver)[ImplementationName(generation)],
                            Does.Contain("FragmentAfter").And.Not.Contain("FragmentBefore"),
                            entry
                        );
                    }

                    Assert.That(replacementText.CharactersRead, Is.EqualTo(replacementText.Length), "Changed fragment");
                    Assert.That(fragmentText.CharactersRead, Is.EqualTo(fragmentText.Length), "Original fragment");
                    Assert.That(layoutText.CharactersRead, Is.EqualTo(2 * layoutText.Length), "Inherited layout read once per iteration");
                }
            );
        }

        [TestCase("include:identity")]
        [TestCase("include")]
        public static void PugSourceGenerator_SharedLiteralEditShouldInvalidateEveryDependentEntry(string directive)
        {
            AdditionalText original = CreateCountingFile("Message.txt", "LiteralBefore", out CountingSourceText originalText);
            ImmutableArray<AdditionalText> files =
            [
                new MemoryAdditionalText(VirtualPath("Entry.pug"), "include Shared.pug"),
                new MemoryAdditionalText(VirtualPath("Other.pug"), "include Shared.pug"),
                new MemoryAdditionalText(VirtualPath("Shared.pug"), $"{directive} Message.txt"),
                original
            ];
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration + "\n" + c_otherDeclaration);
            GeneratorDriver driver = Run(CreateTrackedDriver(files), compilation);
            AdditionalText replacement = CreateCountingFile("Message.txt", "LiteralAfter", out CountingSourceText replacementText);

            driver = Run(driver.ReplaceAdditionalText(original, replacement), compilation);

            Assert.Multiple
            (
                () =>
                {
                    foreach (string entry in s_fragmentCacheEntries)
                    {
                        TemplateGeneration generation = AssertLowering(driver, entry, IncrementalStepRunReason.Modified);
                        Assert.That
                        (
                            GeneratedSources(driver)[ImplementationName(generation)],
                            Does.Contain("LiteralAfter").And.Not.Contain("LiteralBefore"),
                            entry
                        );
                    }

                    Assert.That(originalText.CharactersRead, Is.EqualTo(originalText.Length), "Original literal read once across entries");
                    Assert.That(replacementText.CharactersRead, Is.EqualTo(replacementText.Length), "Changed literal read once across entries");
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_InheritedLayoutEditShouldUseFreshCompositionCache()
        {
            ImmutableArray<AdditionalText> files = CreateInheritedFragmentInputs(out CountingSourceText fragmentText, out CountingSourceText layoutText);
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration + "\n" + c_otherDeclaration);
            GeneratorDriver driver = Run(CreateTrackedDriver(files), compilation);
            AdditionalText
                original = files.Single(file => file.Path == VirtualPath("Layout.pug")),
                replacement = CreateCountingFile
                (
                    "Layout.pug",
                    "article.LayoutAfter\n  block content",
                    out CountingSourceText replacementText
                );

            driver = Run(driver.ReplaceAdditionalText(original, replacement), compilation);

            Assert.Multiple
            (
                () =>
                {
                    foreach (string entry in s_fragmentCacheEntries)
                    {
                        TemplateGeneration generation = AssertLowering(driver, entry, IncrementalStepRunReason.Modified);
                        Assert.That
                        (
                            GeneratedSources(driver)[ImplementationName(generation)],
                            Does.Contain("LayoutAfter").And.Not.Contain("LayoutBefore"),
                            entry
                        );
                    }

                    Assert.That(replacementText.CharactersRead, Is.EqualTo(replacementText.Length), "Changed layout");
                    Assert.That(fragmentText.CharactersRead, Is.EqualTo(2 * fragmentText.Length), "Shared fragment read once per iteration");
                    Assert.That(layoutText.CharactersRead, Is.EqualTo(layoutText.Length), "Original layout");
                }
            );
        }
    }
}
