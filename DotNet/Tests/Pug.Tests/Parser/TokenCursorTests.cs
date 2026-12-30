/********************************************************************************
* TokenCursorTests.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Threading;

using Moq;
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
            using TokenCursor cursor = CreateCursor(s_first, s_second);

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
        public static void MoveNext_ShouldLeaveCursorUntouchedWhenCanceled()
        {
            CancellationToken cancellationToken = new(canceled: true);
            using TokenCursor cursor = new([s_first], cancellationToken);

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
            using TokenCursor cursor = CreateCursor(s_first, s_second);
            cursor.MoveNext();

            Token consumed = cursor.Consume();

            Assert.That(consumed, Is.SameAs(s_first));
            Assert.That(cursor.Current, Is.SameAs(s_second));
            Assert.That(cursor.Previous, Is.SameAs(s_first));
        }

        [Test]
        public static void Consume_ShouldReturnTypedCurrentAndAdvance()
        {
            using TokenCursor cursor = CreateCursor(s_first);
            cursor.MoveNext();

            StartTextToken consumed = cursor.Consume<StartTextToken>();

            Assert.That(consumed, Is.SameAs(s_first));
            Assert.That(cursor.HasCurrent, Is.False);
            Assert.That(cursor.Previous, Is.SameAs(s_first));
        }

        [Test]
        public static void Consume_ShouldThrowAndLeaveCursorUntouchedWhenCurrentIsUnavailable()
        {
            using TokenCursor cursor = CreateCursor(s_first);

            Assert.Throws<InvalidOperationException>(() => cursor.Consume());

            Assert.That(cursor.Current, Is.Null);
            Assert.That(cursor.Previous, Is.Null);
            Assert.That(cursor.MoveNext(), Is.True);
            Assert.That(cursor.Current, Is.SameAs(s_first));
        }

        [Test]
        public static void Consume_ShouldThrowAndLeaveCursorUntouchedWhenTypeDoesNotMatch()
        {
            using TokenCursor cursor = CreateCursor(s_first, s_second);
            cursor.MoveNext();

            Assert.Throws<InvalidOperationException>(() => cursor.Consume<EosToken>());

            Assert.That(cursor.Current, Is.SameAs(s_first));
            Assert.That(cursor.Previous, Is.Null);
        }

        [Test]
        public static void TryConsume_ShouldLeaveCursorUntouchedWhenTypeDoesNotMatch()
        {
            using TokenCursor cursor = CreateCursor(s_first, s_second);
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
            using TokenCursor cursor = CreateCursor(s_first, s_second);
            cursor.MoveNext();

            bool consumed = cursor.TryConsume<StartTextToken>(out StartTextToken? token);

            Assert.That(consumed, Is.True);
            Assert.That(token, Is.SameAs(s_first));
            Assert.That(cursor.Current, Is.SameAs(s_second));
            Assert.That(cursor.Previous, Is.SameAs(s_first));
        }

        [Test]
        public static void Dispose_ShouldReleaseTheEnumeratorBeforeEndOfInput()
        {
            Mock<IEnumerator<Token>> enumerator = new(MockBehavior.Strict);
            enumerator.Setup(value => value.Dispose());
            Mock<IEnumerable<Token>> source = new(MockBehavior.Strict);
            source
                .Setup(value => value.GetEnumerator())
                .Returns(enumerator.Object);

            TokenCursor cursor = new(source.Object);
            cursor.Dispose();

            enumerator.Verify(value => value.Dispose(), Times.Once);
        }
    }
}
