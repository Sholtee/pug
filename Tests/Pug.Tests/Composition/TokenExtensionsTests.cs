/********************************************************************************
* TokenExtensionsTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class TokenExtensionsTests
    {
        [TestCase(false, 0)]
        [TestCase(true, 0)]
        [TestCase(false, 3)]
        [TestCase(true, 3)]
        [TestCase(false, -2)]
        [TestCase(true, -2)]
        public static void Rebase_ShouldAdjustIndentationWithoutMutatingOriginal(bool outdent, int offset)
        {
            SourceSpan span = new(new SourceDocument("Page.pug"), new SourceLocation(2, 1), new SourceLocation(2, 5));
            IndentationToken original = outdent
                ? new OutdentToken { Width = 4, SourceSpan = span }
                : new IndentToken { Width = 4, SourceSpan = span };

            Token rebased = original.Rebase(offset);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(rebased, Is.EqualTo(original with { Width = 4 + offset }));
                    Assert.That(rebased.SourceSpan.Document, Is.SameAs(span.Document));
                    Assert.That(original.Width, Is.EqualTo(4));
                    Assert.That(rebased, offset == 0 ? Is.SameAs(original) : Is.Not.SameAs(original));
                }
            );
        }

        [TestCase(0)]
        [TestCase(3)]
        [TestCase(-2)]
        public static void Rebase_NonIndentationTokensShouldReturnOriginalInstances(int offset)
        {
            SourceSpan span = new(new SourceDocument("Page.pug"), new SourceLocation(1, 1), new SourceLocation(1, 2));
            Token[] tokens =
            [
                new TagToken { Value = "p", SourceSpan = span },
                new NewlineToken { SourceSpan = span },
                new EosToken { SourceSpan = span }
            ];

            Assert.Multiple
            (
                () =>
                {
                    foreach (Token token in tokens)
                        Assert.That(token.Rebase(offset), Is.SameAs(token));
                }
            );
        }
    }
}
