/********************************************************************************
* PugSourceGeneratorTests.CompositionCache.cs                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Linq;
using System.Text;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Moq;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using Lexer;

    internal sealed partial class PugSourceGeneratorTests
    {
        #region Private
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
        #endregion

        [Test]
        public static void PugSourceGenerator_RepeatedIncludeShouldReadPartialOnlyOnce()
        {
            CountingSourceText text = new(SourceText.From("span Shared", Encoding.UTF8));
            Mock<AdditionalText> partial = new(MockBehavior.Strict);
            partial.SetupGet(file => file.Path).Returns(VirtualPath("Shared.pug"));
            partial.Setup(file => file.GetText(It.IsAny<CancellationToken>())).Returns(text);

            GeneratorDriver driver = Run
            (
                CreateTrackedDriver
                (
                    [
                        new MemoryAdditionalText(VirtualPath("Entry.pug"), "include Shared.pug\ninclude Shared.pug"),
                        partial.Object
                    ]
                ),
                CreateCompilation(c_entryDeclaration)
            );
            TemplateGeneration generation = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(generation.Template!.Tokens.OfType<TagToken>().Select(static tag => tag.Value), Is.EqualTo((string[]) ["span", "span"]));
                    Assert.That(text.CharactersRead, Is.EqualTo(text.Length));
                }
            );
        }
    }
}
