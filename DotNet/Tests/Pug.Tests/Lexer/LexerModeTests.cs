/********************************************************************************
* LexerModeTests.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;

using Moq;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class LexerModeTests
    {
        [Test]
        public static void TryTokenize_ShouldUseFirstMatchingRegistration()
        {
            LexerMode
                firstContinuation = new(),
                secondContinuation = new(),
                registrations = new LexerMode()
                    .Register<StartTextToken>(StartTextToken.TryTokenize, firstContinuation)
                    .Register<TextToken>(TextToken.TryTokenize, secondContinuation);
            using SourceReader source = new(new StringReader(" text"));
            List<Token> tokens = [];

            TokenizationResult result = registrations.TryTokenize
            (
                new LexerState
                (
                    source,
                    new DiagnosticBag(),
                    new StringBuilderPool()
                ),
                tokens,
                out LexerMode nextMode
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
                    Assert.That(tokens, Has.Count.EqualTo(1));
                    Assert.That(tokens[0], Is.TypeOf<StartTextToken>());
                    Assert.That(nextMode, Is.SameAs(firstContinuation));
                }
            );
        }

        [Test]
        public static void Register_ShouldUseOwningModeAsImplicitContinuation()
        {
            LexerMode mode = new LexerMode().Register<ClassToken>(ClassToken.TryTokenize);
            using SourceReader source = new(new StringReader(".example"));
            List<Token> tokens = [];

            TokenizationResult result = mode.TryTokenize
            (
                new LexerState
                (
                    source,
                    new DiagnosticBag(),
                    new StringBuilderPool()
                ),
                tokens,
                out LexerMode nextMode
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
                    Assert.That(nextMode, Is.SameAs(mode));
                    Assert.That(tokens, Has.Count.EqualTo(1));
                }
            );
        }

        // Inclusion must not make an implicit continuation point at the including mode.
        [Test]
        public static void Include_ShouldPreserveIncludedModeImplicitContinuation()
        {
            LexerMode
                included = new LexerMode().Register<ClassToken>(ClassToken.TryTokenize),
                mode = new LexerMode().Include(included);
            using SourceReader source = new(new StringReader(".example"));
            List<Token> tokens = [];

            TokenizationResult result = mode.TryTokenize
            (
                new LexerState
                (
                    source,
                    new DiagnosticBag(),
                    new StringBuilderPool()
                ),
                tokens,
                out LexerMode nextMode
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
                    Assert.That(nextMode, Is.SameAs(included));
                }
            );
        }

        [Test]
        public static void ExpectedTokenNames_ShouldRemoveDuplicatesFromIncludedRegistrations()
        {
            LexerMode
                continuation = new(),
                included = new LexerMode().Register<IdToken>(IdToken.TryTokenize, continuation),
                mode = new LexerMode()
                    .Register<IdToken>(IdToken.TryTokenize, continuation)
                    .Include(included);

            Assert.That(mode.ExpectedTokenNames, Is.EqualTo(new[] { nameof(IdToken) }));
        }

        [Test]
        public static void ExpectedTokenNames_ShouldSortIncludedRegistrationNamesOrdinally()
        {
            LexerMode
                continuation = new(),
                included = new LexerMode()
                    .Register<IdToken>(IdToken.TryTokenize, continuation)
                    .Register<ClassToken>(ClassToken.TryTokenize, continuation),
                mode = new LexerMode().Include(included);

            Assert.That(mode.ExpectedTokenNames, Is.EqualTo(new[] { nameof(ClassToken), nameof(IdToken) }));
        }

        [Test]
        public static void ExpectedTokenNames_ShouldReflectRegistrationsMadeAfterEarlierAccess()
        {
            LexerMode
                continuation = new(),
                mode = new LexerMode().Register<IdToken>(IdToken.TryTokenize, continuation);

            IReadOnlyList<string> beforeRegistration = mode.ExpectedTokenNames;

            mode.Register<ClassToken>(ClassToken.TryTokenize, continuation);
            IReadOnlyList<string> afterRegistration = mode.ExpectedTokenNames;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(afterRegistration, Is.Not.SameAs(beforeRegistration));
                    Assert.That(beforeRegistration, Is.EqualTo(new[] { nameof(IdToken) }));
                    Assert.That(afterRegistration, Is.EqualTo(new[] { nameof(ClassToken), nameof(IdToken) }));
                }
            );
        }

        // Snapshots read before freezing are transient; accesses after freezing share a stable snapshot.
        [Test]
        public static void ExpectedTokenNames_ShouldCacheAfterFreeze()
        {
            LexerMode mode = new LexerMode().Register<IdToken>(IdToken.TryTokenize, new LexerMode());
            IReadOnlyList<string> beforeFreeze = mode.ExpectedTokenNames;

            mode.Freeze();
            IReadOnlyList<string> afterFreeze = mode.ExpectedTokenNames;

            Assert.That(afterFreeze, Is.Not.SameAs(beforeFreeze));
            Assert.That(mode.ExpectedTokenNames, Is.SameAs(afterFreeze));
        }

        [Test]
        public static void Register_ShouldSnapshotExpectedTokenNames()
        {
            List<string> expectedTokenNames = ["original"];
            LexerMode mode = new LexerMode().Register<IdToken>(IdToken.TryTokenize, expectedTokenNames);

            expectedTokenNames[0] = "modified";
            IReadOnlyList<string> registeredExpectedTokenNames = mode.ExpectedTokenNames;

            Assert.That(registeredExpectedTokenNames, Is.EqualTo(new[] { "original" }));
        }

        [Test]
        public static void Freeze_ShouldReturnSameInstance()
        {
            LexerMode mode = new();

            Assert.That(mode.Freeze(), Is.SameAs(mode));
        }

        [Test]
        public static void Freeze_ShouldAllowRepeatedCalls()
        {
            LexerMode mode = new();
            mode.Freeze();

            Assert.DoesNotThrow(() => mode.Freeze());
        }

        // A cycle must not prevent Freeze from reaching and locking every participating mode.
        [Test]
        public static void Freeze_ShouldFreezeEveryModeInCycle()
        {
            LexerMode
                first = new(),
                second = new();
            first.Register<IdToken>(IdToken.TryTokenize, second);
            second.Register<ClassToken>(ClassToken.TryTokenize, first);

            first.Freeze();

            Assert.Multiple
            (
                () =>
                {
                    Assert.Throws<NotSupportedException>(() => first.Register<IdToken>(IdToken.TryTokenize, second));
                    Assert.Throws<NotSupportedException>(() => second.Register<IdToken>(IdToken.TryTokenize, first));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldReturnNoMatchWhenNoRegistrationMatches()
        {
            LexerMode registrations = new LexerMode()
                .Register<ClassToken>(ClassToken.TryTokenize, new LexerMode())
                .Register<IdToken>(IdToken.TryTokenize, new LexerMode());
            using SourceReader source = new(new StringReader("?"));
            TokenizationResult result = registrations.TryTokenize
            (
                new LexerState
                (
                    source,
                    new DiagnosticBag(),
                    new StringBuilderPool()
                ),
                [],
                out _
            );

            Assert.That(result, Is.EqualTo(TokenizationResult.NoMatch));
        }

        // Diagnostics present before dispatch and those emitted by the matching rule retain their identity and order.
        [Test]
        public static void Register_ShouldPreserveReportedDiagnosticOrder()
        {
            using SourceReader source = new(new StringReader(".example"));
            DiagnosticBag diagnostics = new();
            Diagnostic
                prior = new("TEST001", "Earlier error", DiagnosticSeverity.Error),
                first = new("TEST001", "Attempt warning", DiagnosticSeverity.Warning),
                second = new("TEST001", "Attempt error", DiagnosticSeverity.Error);

            diagnostics.Add(prior);
            Mock<TryTokenizeDelegate<ClassToken>> tryTokenize = new(MockBehavior.Strict);
            tryTokenize
                .Setup(static tokenize => tokenize(It.IsAny<LexerState>(), out It.Ref<ClassToken>.IsAny))
                .Returns
                (
                    (LexerState state, out ClassToken token) =>
                    {
                        TokenizationResult result = ClassToken.TryTokenize(state, out token);
                        state.Diagnostics.Add(first);
                        state.Diagnostics.Add(second);
                        return result;
                    }
                );
            LexerMode mode = new LexerMode().Register(tryTokenize.Object);

            mode.TryTokenize
            (
                new LexerState
                (
                    source,
                    diagnostics,
                    new StringBuilderPool()
                ),
                [],
                out _
            );

            Assert.That
            (
                diagnostics,
                Is.EqualTo(new[] { prior, first, second }).Using<Diagnostic>((actual, expected) => ReferenceEquals(actual, expected))
            );
            tryTokenize.Verify
            (
                static tokenize => tokenize(It.IsAny<LexerState>(), out It.Ref<ClassToken>.IsAny),
                Times.Once
            );
        }

        // A delegate may assign its out token before reporting that tokenization was unsuccessful.
        [TestCase(TokenizationResult.NoMatch)]
        [TestCase(TokenizationResult.Error)]
        public static void Register_ShouldDiscardTokensFromUnsuccessfulResults(TokenizationResult result)
        {
            using SourceReader source = new(new StringReader(".example"));
            ClassToken unexpectedToken = new() { Value = "example", SourceSpan = default };
            Mock<TryTokenizeDelegate<ClassToken>> tokenize = new(MockBehavior.Strict);
            tokenize
                .Setup(rule => rule(It.IsAny<LexerState>(), out unexpectedToken))
                .Returns(result);
            LexerMode mode = new LexerMode().Register(tokenize.Object);
            List<Token> tokens = [];

            mode.TryTokenize
            (
                new LexerState
                (
                    source,
                    new DiagnosticBag(),
                    new StringBuilderPool()
                ),
                tokens,
                out _
            );

            Assert.That(tokens, Is.Empty);
        }
    }
}
