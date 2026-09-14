/********************************************************************************
* TokenCursorTests.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Threading;

using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class TokenCursorTests
    {
        #region Private
        private static readonly StartTextToken s_first = new()
        {
            SourceSpan = new
            (
                null,
                new SourceLocation(1, 1),
                new SourceLocation(1, 2)
            )
        };

        private static readonly EosToken s_second = new()
        {
            SourceSpan = new
            (
                null,
                new SourceLocation(1, 2),
                new SourceLocation(1, 2)
            )
        };

        private static TokenCursor CreateCursor(params Token[] tokens) => new(tokens);
        #endregion

        [Test]
        public static void MoveNext_ShouldTrackCurrentAndPrevious()
        {
            TokenCursor cursor = CreateCursor(s_first, s_second);

            Assert.That(cursor.HasCurrent, Is.False);
            Assert.That(cursor.Current, Is.Null);
            Assert.That(cursor.Previous, Is.Null);

            Assert.That(cursor.MoveNext(), Is.True);
            Assert.That(cursor.HasCurrent, Is.True);
            Assert.That(cursor.Current, Is.SameAs(s_first));
            Assert.That(cursor.Previous, Is.Null);

            Assert.That(cursor.MoveNext(), Is.True);
            Assert.That(cursor.Current, Is.SameAs(s_second));
            Assert.That(cursor.Previous, Is.SameAs(s_first));

            Assert.That(cursor.MoveNext(), Is.False);
            Assert.That(cursor.HasCurrent, Is.False);
            Assert.That(cursor.Current, Is.Null);
            Assert.That(cursor.Previous, Is.SameAs(s_second));

            Assert.That(cursor.MoveNext(), Is.False);
            Assert.That(cursor.Previous, Is.SameAs(s_second));
        }

        [Test]
        public static void MoveNext_CanceledTokenShouldLeaveCursorUntouched()
        {
            CancellationToken cancellationToken = new(canceled: true);
            TokenCursor cursor = new([s_first], cancellationToken);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => cursor.MoveNext())!;

            Assert.Multiple(() =>
            {
                Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
                Assert.That(cursor.Current, Is.Null);
                Assert.That(cursor.Previous, Is.Null);
            });
        }

        [Test]
        public static void Consume_ShouldReturnCurrentAndAdvance()
        {
            TokenCursor cursor = CreateCursor(s_first, s_second);
            cursor.MoveNext();

            Token consumed = cursor.Consume();

            Assert.That(consumed, Is.SameAs(s_first));
            Assert.That(cursor.Current, Is.SameAs(s_second));
            Assert.That(cursor.Previous, Is.SameAs(s_first));
        }

        [Test]
        public static void Consume_ShouldReturnTypedCurrentAndAdvance()
        {
            TokenCursor cursor = CreateCursor(s_first);
            cursor.MoveNext();

            StartTextToken consumed = cursor.Consume<StartTextToken>();

            Assert.That(consumed, Is.SameAs(s_first));
            Assert.That(cursor.HasCurrent, Is.False);
            Assert.That(cursor.Previous, Is.SameAs(s_first));
        }

        [Test]
        public static void Consume_ShouldThrowAndLeaveCursorUntouchedWhenCurrentIsUnavailable()
        {
            TokenCursor cursor = CreateCursor(s_first);

            Assert.Throws<InvalidOperationException>(() => cursor.Consume());

            Assert.That(cursor.Current, Is.Null);
            Assert.That(cursor.Previous, Is.Null);
            Assert.That(cursor.MoveNext(), Is.True);
            Assert.That(cursor.Current, Is.SameAs(s_first));
        }

        [Test]
        public static void Consume_ShouldThrowAndLeaveCursorUntouchedWhenTypeDoesNotMatch()
        {
            TokenCursor cursor = CreateCursor(s_first, s_second);
            cursor.MoveNext();

            Assert.Throws<InvalidOperationException>(() => cursor.Consume<EosToken>());

            Assert.That(cursor.Current, Is.SameAs(s_first));
            Assert.That(cursor.Previous, Is.Null);
        }

        [Test]
        public static void TryConsume_ShouldLeaveCursorUntouchedWhenTypeDoesNotMatch()
        {
            TokenCursor cursor = CreateCursor(s_first, s_second);
            cursor.MoveNext();

            bool consumed = cursor.TryConsume<EosToken>(out EosToken? token);

            Assert.That(consumed, Is.False);
            Assert.That(token, Is.Null);
            Assert.That(cursor.Current, Is.SameAs(s_first));
            Assert.That(cursor.Previous, Is.Null);
        }

        [Test]
        public static void TryConsume_ShouldReturnTokenAndAdvanceWhenTypeMatches()
        {
            TokenCursor cursor = CreateCursor(s_first, s_second);
            cursor.MoveNext();

            bool consumed = cursor.TryConsume<StartTextToken>(out StartTextToken? token);

            Assert.That(consumed, Is.True);
            Assert.That(token, Is.SameAs(s_first));
            Assert.That(cursor.Current, Is.SameAs(s_second));
            Assert.That(cursor.Previous, Is.SameAs(s_first));
        }
    }
}
