/********************************************************************************
* LexerModeTests.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class LexerModeTests
    {
        [Test]
        public static void TryTokenize_ShouldUseTheFirstSuccessfulRegistrationAndItsContinuation()
        {
            LexerMode
                firstContinuation = new(),
                secondContinuation = new(),
                registrations = new LexerMode()
                    .Register<StartTextToken>(StartTextToken.TryTokenize, firstContinuation)
                    .Register<TextToken>(TextToken.TryTokenize, secondContinuation);
            using SourceReader source = new(new StringReader(" text"));
            List<Token> tokens = [];

            TokenizationResult result = registrations.TryTokenize(new LexerState(source, new DiagnosticBag()), tokens, out LexerMode nextMode);

            Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
            Assert.That(tokens, Has.Count.EqualTo(1));
            Assert.That(tokens[0], Is.TypeOf<StartTextToken>());
            Assert.That(nextMode, Is.SameAs(firstContinuation));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [Test]
        public static void TryTokenize_ShouldRemainInTheModeWhenNoContinuationIsSpecified()
        {
            LexerMode mode = new LexerMode().Register<ClassToken>(ClassToken.TryTokenize);
            using SourceReader source = new(new StringReader(".example"));
            List<Token> tokens = [];

            TokenizationResult result = mode.TryTokenize(new LexerState(source, new DiagnosticBag()), tokens, out LexerMode nextMode);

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

        [Test]
        public static void Include_ShouldPreserveTheIncludedModesImplicitContinuation()
        {
            LexerMode
                included = new LexerMode().Register<ClassToken>(ClassToken.TryTokenize),
                mode = new LexerMode().Include(included);
            using SourceReader source = new(new StringReader(".example"));
            List<Token> tokens = [];

            TokenizationResult result = mode.TryTokenize(new LexerState(source, new DiagnosticBag()), tokens, out LexerMode nextMode);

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
        public static void ExpectedTokenNames_ShouldSortAndRemoveDuplicatesFromIncludedRegistrations()
        {
            LexerMode
                continuation = new(),
                included = new LexerMode()
                    .Register<IdToken>(IdToken.TryTokenize, continuation)
                    .Register<ClassToken>(ClassToken.TryTokenize, continuation),
                registrations = new LexerMode()
                    .Register<IdToken>(IdToken.TryTokenize, continuation)
                    .Include(included)
                    .Register<ClassToken>(ClassToken.TryTokenize, continuation);

            Assert.That(registrations.ExpectedTokenNames, Is.EqualTo(new[] { nameof(ClassToken), nameof(IdToken) }));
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

            Assert.That(afterRegistration, Is.Not.SameAs(beforeRegistration));
            Assert.That(beforeRegistration, Has.Count.EqualTo(1));
            Assert.That(beforeRegistration[0], Is.EqualTo(nameof(IdToken)));
            Assert.That(afterRegistration, Has.Count.EqualTo(2));
            Assert.That(afterRegistration[0], Is.EqualTo(nameof(ClassToken)));
            Assert.That(afterRegistration[1], Is.EqualTo(nameof(IdToken)));
        }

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

            Assert.That(registeredExpectedTokenNames, Has.Count.EqualTo(1));
            Assert.That(registeredExpectedTokenNames[0], Is.EqualTo("original"));
        }

        [Test]
        public static void Freeze_ShouldRecursivelyFreezeCycles()
        {
            LexerMode
                first = new(),
                second = new();
            first.Register<IdToken>(IdToken.TryTokenize, second);
            second.Register<ClassToken>(ClassToken.TryTokenize, first);

            LexerMode frozen = first.Freeze();

            Assert.That(frozen, Is.SameAs(first));
            Assert.That(first.Freeze(), Is.SameAs(first));
            Assert.Throws<NotSupportedException>(() => second.Register<IdToken>(IdToken.TryTokenize, first));
        }

        [Test]
        public static void TryTokenize_ShouldReturnFailureWhenNoRegistrationMatches()
        {
            LexerMode registrations = new LexerMode()
                .Register<ClassToken>(ClassToken.TryTokenize, new LexerMode())
                .Register<IdToken>(IdToken.TryTokenize, new LexerMode());
            using SourceReader source = new(new StringReader("?"));
            List<Token> tokens = [];

            TokenizationResult result = registrations.TryTokenize(new LexerState(source, new DiagnosticBag()), tokens, out LexerMode nextMode);

            Assert.That(result, Is.EqualTo(TokenizationResult.NoMatch));
            Assert.That(tokens, Is.Empty);
            Assert.That(nextMode, Is.Null);
            Assert.That(registrations.ExpectedTokenNames, Is.EqualTo(new[] { nameof(ClassToken), nameof(IdToken) }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, 1).ToString(), Is.EqualTo("?"));
        }

        [TestCase(SourceDiagnosticSeverity.Warning, false)]
        [TestCase(SourceDiagnosticSeverity.Error, true)]
        public static void Register_MatchedTokenShouldAttachOnlyItsAttemptDiagnostics(SourceDiagnosticSeverity severity, bool hasErrors)
        {
            using SourceReader source = new(new StringReader(".example"));
            DiagnosticBag diagnostics = new();
            SourceDiagnostic
                prior = new("Earlier error", SourceDiagnosticSeverity.Error),
                first = new("First diagnostic", severity),
                second = new("Second diagnostic", severity);

            diagnostics.Add(prior);
            LexerMode mode = new LexerMode().Register<ClassToken>
            (
                (LexerState state, out ClassToken token) =>
                {
                    TokenizationResult result = ClassToken.TryTokenize(state, out token);
                    state.Diagnostics.Add(first);
                    state.Diagnostics.Add(second);
                    return result;
                }
            );
            List<Token> tokens = [];

            mode.TryTokenize(new LexerState(source, diagnostics), tokens, out _);

            Assert.That(tokens, Has.Count.EqualTo(1));
            Assert.That(tokens[0], Is.TypeOf<ClassToken>());
            ClassToken recognizedToken = (ClassToken) tokens[0];
            IReadOnlyList<SourceDiagnostic> reported = diagnostics.ToReadOnlyList();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(recognizedToken.Value, Is.EqualTo("example"));
                    Assert.That(recognizedToken.Diagnostics, Has.Count.EqualTo(2));
                    Assert.That(recognizedToken.Diagnostics[0], Is.SameAs(first));
                    Assert.That(recognizedToken.Diagnostics[1], Is.SameAs(second));
                    Assert.That(recognizedToken.HasErrors, Is.EqualTo(hasErrors));
                    Assert.That(reported, Has.Count.EqualTo(3));
                    Assert.That(reported[0], Is.SameAs(prior));
                    Assert.That(reported[1], Is.SameAs(recognizedToken.Diagnostics[0]));
                    Assert.That(reported[2], Is.SameAs(recognizedToken.Diagnostics[1]));
                }
            );
        }

        [TestCase(TokenizationResult.NoMatch)]
        [TestCase(TokenizationResult.Error)]
        public static void Register_UnsuccessfulAttemptShouldNotPublishItsOutToken(TokenizationResult result)
        {
            using SourceReader source = new(new StringReader(".example"));
            ClassToken unexpectedToken = new()
            {
                Value = "example",
                SourceSpan = new(source.Document, source.Location, source.Location)
            };
            LexerMode mode = new LexerMode().Register<ClassToken>
            (
                (LexerState state, out ClassToken token) =>
                {
                    token = unexpectedToken;
                    return result;
                }
            );
            List<Token> tokens = [];

            mode.TryTokenize(new LexerState(source, new DiagnosticBag()), tokens, out _);

            Assert.That(tokens, Is.Empty);
        }
    }
}
