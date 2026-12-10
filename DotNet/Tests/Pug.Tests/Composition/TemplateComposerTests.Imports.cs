/********************************************************************************
* TemplateComposerTests.Imports.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;

    internal sealed partial class TemplateComposerTests
    {
        [Test]
        public static void Compose_ShouldNormalizeUsingsWithoutDuplicates()
        {
            ComposedTemplate template = ComposeFixture("Includes", "DistinctUsings");
            IReadOnlyList<Token> tokens = template.Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Usings.Select(static @using => @using.ToFullString()), Is.EquivalentTo((string[]) ["System.Text", "System.Collections.Generic", "System.IO"]));
                    Assert.That(tokens.Any(static token => token is UsingToken), Is.False);
                }
            );
        }

        [TestCase("Extends", "PreambleAndUsings", TestName = "Compose_ShouldCollectUsingsSeparatedBySilentComments")]
        [TestCase("Extends", "RenderedCommentPreamble", TestName = "Compose_ShouldStopCollectingUsingsAfterRenderedComment")]
        [TestCase("Includes", "WhitespaceSeparatedUsings", TestName = "Compose_ShouldCollectUsingsSeparatedByWhitespace")]
        [TestCase("Mixed", "IncludedExtends", TestName = "Compose_ShouldCollectUsingsAcrossIncludedInheritance")]
        public static void Compose_ShouldExtractPhysicalPreamble(string category, string fixture)
        {
            ComposedTemplate template = ComposeFixture(category, fixture);

            Assert.That(TokenWriter.Stringify(template.Tokens!), Is.EqualTo(ReadExpected(category, fixture, "Expected.pug")));
            Assert.That
            (
                template.Usings.Select(static @using => @using.ToFullString()),
                Is.EquivalentTo
                (
                    File.ReadAllLines
                    (
                        Path.Combine
                        (
                            FixtureDirectory(category, fixture),
                            "Expected.Usings.txt"
                        )
                    )
                )
            );
        }
    }
}
