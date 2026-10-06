/********************************************************************************
* TemplateCacheKeyTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    [TestFixture]
    internal sealed class TemplateCacheKeyTests
    {
        [Test]
        public static void Equals_EquivalentPathsAndDiagnosticNamesShouldHaveEqualHashCodes()
        {
            TemplateCacheKey
                relative = new(new TemplateReference(new SourceDocument("Logical.pug", Path.Combine("Templates", ".", "Page.pug")))),
                absolute = new(new TemplateReference(new SourceDocument("Logical.pug", Path.GetFullPath(Path.Combine("Templates", "Page.pug")))));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(relative, Is.EqualTo(absolute));
                    Assert.That(relative.GetHashCode(), Is.EqualTo(absolute.GetHashCode()));
                }
            );
        }

        [TestCase("Page.pug", "logical.pug")]
        [TestCase("Other.pug", "Logical.pug")]
        public static void Equals_DifferentPathOrCaseSensitiveDiagnosticNameShouldNotMatch(string path, string name)
        {
            TemplateCacheKey
                original = new(new TemplateReference(new SourceDocument("Logical.pug", "Page.pug"))),
                other = new(new TemplateReference(new SourceDocument(name, path)));

            Assert.That(original, Is.Not.EqualTo(other));
        }
    }
}
