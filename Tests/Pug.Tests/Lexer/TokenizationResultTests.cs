/********************************************************************************
* TokenizationResultTests.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Moq;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class TokenizationResultTests
    {
        #region Private
        private static LexerMode CreateCompositeMode(TokenizationResult result, LexerMode continuation)
        {
            LexerMode mode = new();
            mode.RegisterComposite
            (
                (state, output) =>
                {
                    SourceDiagnostic diagnostic = new("Composite error", SourceDiagnosticSeverity.Error, state.Source.Location, state.Source.Document);
                    state.Diagnostics.Add(diagnostic);
                    TextToken.TryTokenize(state, out TextToken token);
                    output.Add(token);
                    return result;
                },
                continuation
            );
            return mode;
        }
        #endregion

        [TestCase(TokenizationResult.NoMatch)]
        [TestCase(TokenizationResult.Matched)]
        [TestCase(TokenizationResult.Error)]
        public static void TryTokenize_ShouldReturnCompositeResult(TokenizationResult expected)
        {
            using SourceReader source = new(new StringReader(""));
            LexerMode mode = new();
            mode.RegisterComposite((_, _) => expected, mode);

            TokenizationResult result = mode.TryTokenize(new(source, new DiagnosticBag()), [], out _);

            Assert.That(result, Is.EqualTo(expected));
        }

        [Test]
        public static void TryTokenize_NoMatchShouldTryNextRule()
        {
            using SourceReader source = new(new StringReader(""));
            LexerMode mode = new();
            mode.RegisterComposite(static (_, _) => TokenizationResult.NoMatch, new LexerMode());
            mode.RegisterComposite(static (_, _) => TokenizationResult.Matched, mode);

            TokenizationResult result = mode.TryTokenize(new(source, new DiagnosticBag()), [], out _);

            Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
        }

        [TestCase(TokenizationResult.Matched)]
        [TestCase(TokenizationResult.Error)]
        public static void TryTokenize_RecognizedResultShouldSkipFallback(TokenizationResult result)
        {
            using SourceReader source = new(new StringReader(""));
            Mock<TryTokenizeCompositeDelegate> fallback = new(MockBehavior.Strict);
            fallback.Setup(static tokenize => tokenize(It.IsAny<LexerState>(), It.IsAny<IList<Token>>())).Returns(TokenizationResult.NoMatch);
            LexerMode mode = new();
            mode.RegisterComposite((_, _) => result, mode);
            mode.RegisterComposite(fallback.Object, mode);

            mode.TryTokenize(new(source, new DiagnosticBag()), [], out _);

            fallback.Verify(static tokenize => tokenize(It.IsAny<LexerState>(), It.IsAny<IList<Token>>()), Times.Never);
        }

        [Test]
        public static void TryTokenize_ShouldSelectMatchingContinuation()
        {
            using SourceReader source = new(new StringReader(""));
            LexerMode mode = new(), continuation = new();
            mode.RegisterComposite(static (_, _) => TokenizationResult.NoMatch, new LexerMode());
            mode.RegisterComposite(static (_, _) => TokenizationResult.Matched, continuation);

            mode.TryTokenize(new(source, new DiagnosticBag()), [], out LexerMode nextMode);

            // A declined rule's continuation must not replace the successful rule's continuation.
            Assert.That(nextMode, Is.SameAs(continuation));
        }

        [TestCase(TokenizationResult.NoMatch)]
        [TestCase(TokenizationResult.Error)]
        public static void TryTokenize_UnmatchedResultShouldClearContinuation(TokenizationResult result)
        {
            using SourceReader source = new(new StringReader(""));
            LexerMode mode = new();
            mode.RegisterComposite((_, _) => result, new LexerMode());

            mode.TryTokenize(new(source, new DiagnosticBag()), [], out LexerMode nextMode);

            Assert.That(nextMode, Is.Null);
        }

        [Test]
        public static void Tokenize_CompositeMatchShouldPreserveOutput()
        {
            using SourceReader source = new(new StringReader(""));
            DiagnosticBag diagnostics = new();
            SourceDiagnostic diagnostic = new("Composite error", SourceDiagnosticSeverity.Error);
            Token
                first = new TextToken { Value = "x", SourceSpan = default },
                second = new EosToken { SourceSpan = default };
            LexerMode mode = new();
            mode.RegisterComposite
            (
                (state, output) =>
                {
                    state.Diagnostics.Add(diagnostic);
                    output.Add(first);
                    output.Add(second);
                    return TokenizationResult.Matched;
                },
                mode
            );

            Token[] tokens = Lexer.Tokenize(source, mode, diagnostics).ToArray();

            // Reported errors do not turn a matched composite into a recovery request.
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens, Has.Length.EqualTo(2));
                    Assert.That(tokens[0], Is.SameAs(first));
                    Assert.That(tokens[1], Is.SameAs(second));
                }
            );
        }

        [Test]
        public static void Tokenize_CompositeMatchShouldFollowContinuation()
        {
            using SourceReader source = new(new StringReader("body"));
            Mock<TryTokenizeCompositeDelegate> continuationRule = new(MockBehavior.Strict);
            continuationRule
                .Setup(static tokenize => tokenize(It.IsAny<LexerState>(), It.IsAny<IList<Token>>()))
                .Returns((LexerState state, IList<Token> output) => EosToken.TryTokenize(state, output));
            LexerMode continuation = new();
            continuation.RegisterComposite(continuationRule.Object, continuation);
            LexerMode mode = CreateCompositeMode(TokenizationResult.Matched, continuation);

            _ = Lexer.Tokenize(source, mode, new DiagnosticBag()).ToArray();

            continuationRule.Verify(static tokenize => tokenize(It.IsAny<LexerState>(), It.IsAny<IList<Token>>()), Times.Once);
        }

        [Test]
        public static void Tokenize_CompositeErrorShouldDiscardOutput()
        {
            using SourceReader source = new(new StringReader("broken"));
            LexerMode mode = CreateCompositeMode(TokenizationResult.Error, new LexerMode());

            Token[] tokens = Lexer.Tokenize(source, mode, new DiagnosticBag()).ToArray();

            // The composite produced a TextToken before requesting recovery.
            Assert.That(tokens.OfType<TextToken>(), Is.Empty);
        }

        [Test]
        public static void Tokenize_CompositeErrorShouldResumeStatements()
        {
            using SourceReader source = new(new StringReader("broken\np ok"));
            LexerMode mode = CreateCompositeMode(TokenizationResult.Error, new LexerMode());

            Token[] tokens = Lexer.Tokenize(source, mode, new DiagnosticBag()).ToArray();

            // Recovery resumes with the normal statement mode, not the registered continuation.
            Assert.That(tokens.OfType<TagToken>().Single().Value, Is.EqualTo("p"));
        }

        [Test]
        public static void Tokenize_CompositeErrorShouldPreserveReportedDiagnostics()
        {
            using SourceReader source = new(new StringReader("broken"));
            DiagnosticBag diagnostics = new();
            LexerMode mode = CreateCompositeMode(TokenizationResult.Error, new LexerMode());

            _ = Lexer.Tokenize(source, mode, diagnostics).ToArray();

            SourceDiagnostic diagnostic = diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Message, Is.EqualTo("Composite error"));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }
    }
}
