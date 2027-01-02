/********************************************************************************
* PugSourceGeneratorTests.CompositionCache.cs                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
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

        private readonly record struct InheritedFragmentInputs(ImmutableArray<AdditionalText> Files, CountingSourceText Fragment, CountingSourceText Layout);

        private static InheritedFragmentInputs CreateInheritedFragmentInputs()
        {
            ImmutableArray<AdditionalText> files =
            [
                Template("Entry.pug", "include Shared.pug"),
                Template("Other.pug", "include Shared.pug"),
                CreateCountingFile("Shared.pug", "extends Layout.pug\nblock content\n  span FragmentBefore", out CountingSourceText fragment),
                CreateCountingFile("Layout.pug", "main.LayoutBefore\n  block content", out CountingSourceText layout)
            ];
            return new InheritedFragmentInputs(files, fragment, layout);
        }

        private static void AssertDependentImplementationsChanged(GeneratorDriver driver, string before, string after)
        {
            Dictionary<string, string> sources = GeneratedSources(driver);
            foreach (string entry in s_fragmentCacheEntries)
            {
                TemplateGeneration generation = AssertLowering(driver, entry, IncrementalStepRunReason.Modified);
                Assert.That(sources[ImplementationName(generation)], Does.Contain(after).And.Not.Contain(before), entry);
            }
        }
        #endregion

        [TestCase("include Shared.pug\ninclude Shared.pug", TestName = "PugSourceGenerator_RepeatedIncludeShouldReadPartialOnlyOnce")]
        [TestCase("include First.pug\ninclude Second.pug", TestName = "PugSourceGenerator_TransitiveIncludesShouldReadPartialOnlyOnce")]
        public static void PugSourceGenerator_IncludesShouldReadPartialOnlyOnce(string entrySource)
        {
            AdditionalText partial = CreateCountingFile("Shared.pug", "span Shared", out CountingSourceText text);

            GeneratorDriver driver = Run
            (
                CreateTrackedDriver
                (
                    [
                        Template("Entry.pug", entrySource),
                        Template("First.pug", "include Shared.pug"),
                        Template("Second.pug", "include Shared.pug"),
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
            InheritedFragmentInputs inputs = CreateInheritedFragmentInputs();
            GeneratorDriver driver = Run
            (
                CreateTrackedDriver(inputs.Files),
                CreateCompilation(c_entryAndOtherDeclarations)
            );

            Assert.Multiple
            (
                () =>
                {
                    foreach (string entry in s_fragmentCacheEntries)
                    {
                        TemplateGeneration generation = AssertLowering(driver, entry, IncrementalStepRunReason.New);
                        Assert.That(generation.Template!.Tokens!.OfType<TagToken>().Select(static tag => tag.Value), Is.EqualTo((string[]) ["main", "span"]), entry);
                    }

                    Assert.That(inputs.Fragment.CharactersRead, Is.EqualTo(inputs.Fragment.Length), "Shared fragment");
                    Assert.That(inputs.Layout.CharactersRead, Is.EqualTo(inputs.Layout.Length), "Inherited layout");
                }
            );
        }

        [TestCase("Shared.pug", "extends Layout.pug\nblock content\n  strong FragmentAfter", "FragmentBefore", "FragmentAfter", TestName = "PugSourceGenerator_SharedFragmentEditShouldUseFreshCompositionCache")]
        [TestCase("Layout.pug", "article.LayoutAfter\n  block content", "LayoutBefore", "LayoutAfter", TestName = "PugSourceGenerator_InheritedLayoutEditShouldUseFreshCompositionCache")]
        public static void PugSourceGenerator_DependencyEditShouldUseFreshCompositionCache(string fileName, string content, string before, string after)
        {
            InheritedFragmentInputs inputs = CreateInheritedFragmentInputs();
            (CountingSourceText originalText, CountingSourceText unchangedText) = fileName is "Shared.pug"
                ? (inputs.Fragment, inputs.Layout)
                : (inputs.Layout, inputs.Fragment);
            CSharpCompilation compilation = CreateCompilation(c_entryAndOtherDeclarations);
            GeneratorDriver driver = Run
            (
                CreateTrackedDriver(inputs.Files),
                compilation
            );
            AdditionalText
                original = inputs.Files.Single
                (
                    file => file.Path == VirtualPath(fileName)
                ),
                replacement = CreateCountingFile(fileName, content, out CountingSourceText replacementText);

            driver = Run
            (
                driver.ReplaceAdditionalText(original, replacement),
                compilation
            );

            Assert.Multiple
            (
                () =>
                {
                    AssertDependentImplementationsChanged(driver, before, after);
                    Assert.That(replacementText.CharactersRead, Is.EqualTo(replacementText.Length), "Changed dependency");
                    Assert.That(originalText.CharactersRead, Is.EqualTo(originalText.Length), "Original dependency");
                    Assert.That(unchangedText.CharactersRead, Is.EqualTo(2 * unchangedText.Length), "Unchanged dependency read once per iteration");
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
                Template("Entry.pug", "include Shared.pug"),
                Template("Other.pug", "include Shared.pug"),
                Template("Shared.pug", $"{directive} Message.txt"),
                original
            ];
            CSharpCompilation compilation = CreateCompilation(c_entryAndOtherDeclarations);
            GeneratorDriver driver = Run(CreateTrackedDriver(files), compilation);
            AdditionalText replacement = CreateCountingFile("Message.txt", "LiteralAfter", out CountingSourceText replacementText);

            driver = Run(driver.ReplaceAdditionalText(original, replacement), compilation);

            Assert.Multiple
            (
                () =>
                {
                    AssertDependentImplementationsChanged(driver, "LiteralBefore", "LiteralAfter");
                    Assert.That(originalText.CharactersRead, Is.EqualTo(originalText.Length), "Original literal read once across entries");
                    Assert.That(replacementText.CharactersRead, Is.EqualTo(replacementText.Length), "Changed literal read once across entries");
                }
            );
        }
    }
}
