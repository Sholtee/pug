/********************************************************************************
* TokenExtensionsTests.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class TokenExtensionsTests
    {
        private static Token[] NonIndentationTokens =>
        [
            new TagToken { Value = "p", SourceSpan = default },
            new NewlineToken { SourceSpan = default },
            new EosToken { SourceSpan = default }
        ];

        [TestCase(false, 0, 4)]
        [TestCase(true, 0, 4)]
        [TestCase(false, 3, 7)]
        [TestCase(true, 3, 7)]
        [TestCase(false, -2, 2)]
        [TestCase(true, -2, 2)]
        public static void Rebase_ShouldAdjustIndentationWithoutMutatingOriginal(bool outdent, int offset, int expectedWidth)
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
                    Assert.That(rebased, Is.EqualTo(original with { Width = expectedWidth }));
                    Assert.That(rebased.SourceSpan.Document, Is.SameAs(span.Document));
                    Assert.That(original.Width, Is.EqualTo(4));
                    Assert.That(rebased, offset == 0 ? Is.SameAs(original) : Is.Not.SameAs(original));
                }
            );
        }

        [Test]
        public static void Rebase_ShouldRetainNonIndentationToken([ValueSource(nameof(NonIndentationTokens))] Token token, [Values(0, 3, -2)] int offset)
        {
            Assert.That(token.Rebase(offset), Is.SameAs(token));
        }
    }
}
