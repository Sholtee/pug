/********************************************************************************
* TokenizationResultTests.cs                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Moq;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using TestUtilities;

    [TestFixture]
    internal sealed class TokenizationResultTests
    {
        #region Private
        private static LexerMode CreateCompositeMode(TokenizationResult result, LexerMode continuation)
        {
            Mock<TryTokenizeCompositeDelegate> tokenize = new(MockBehavior.Strict);
            tokenize
                .Setup(static rule => rule(It.IsAny<LexerState>(), It.IsAny<IList<Token>>()))
                .Returns
                (
                    (LexerState state, IList<Token> output) =>
                    {
                        Diagnostic diagnostic = new("TEST001", "Composite error", DiagnosticSeverity.Error, state.Source.Location, state.Source.Document);
                        state.Diagnostics.Add(diagnostic);
                        TextToken.TryTokenize(state, out TextToken token);
                        output.Add(token);
                        return result;
                    }
                );
            return new LexerMode().RegisterComposite(tokenize.Object, continuation);
        }
        #endregion

        [TestCase("text", TokenizationResult.NoMatch)]
        [TestCase("\nspan", TokenizationResult.Matched)]
        [TestCase("\n \tspan", TokenizationResult.Error)]
        public static void TryTokenize_ShouldReturnCompositeResult(string input, TokenizationResult expected)
        {
            using SourceReader source = new(new StringReader(input));
            LexerMode mode = new();
            mode.RegisterComposite(LayoutToken.TryTokenize, mode);

            TokenizationResult result = mode.TryTokenize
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

            Assert.That(result, Is.EqualTo(expected));
        }

        [Test]
        public static void TryTokenize_NoMatchShouldTryNextRule()
        {
            using SourceReader source = new(new StringReader("\nspan"));
            LexerMode mode = new();
            mode.RegisterComposite(EosToken.TryTokenize, new LexerMode());
            mode.RegisterComposite(LayoutToken.TryTokenize, mode);

            TokenizationResult result = mode.TryTokenize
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

            Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
        }

        [TestCase("\nspan")]
        [TestCase("\n \tspan")]
        public static void TryTokenize_RecognizedResultShouldSkipFallback(string input)
        {
            using SourceReader source = new(new StringReader(input));
            Mock<TryTokenizeCompositeDelegate> fallback = new(MockBehavior.Strict);
            LexerMode mode = new();
            mode.RegisterComposite(LayoutToken.TryTokenize, mode);
            mode.RegisterComposite(fallback.Object, mode);

            mode.TryTokenize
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

            fallback.Verify(static tokenize => tokenize(It.IsAny<LexerState>(), It.IsAny<IList<Token>>()), Times.Never);
        }

        [Test]
        public static void TryTokenize_ShouldSelectMatchingContinuation()
        {
            using SourceReader source = new(new StringReader("\nspan"));
            LexerMode mode = new(), continuation = new();
            mode.RegisterComposite(EosToken.TryTokenize, new LexerMode());
            mode.RegisterComposite(LayoutToken.TryTokenize, continuation);

            mode.TryTokenize
            (
                new LexerState
                (
                    source,
                    new DiagnosticBag(),
                    new StringBuilderPool()
                ),
                [],
                out LexerMode nextMode
            );

            // A declined rule's continuation must not replace the successful rule's continuation.
            Assert.That(nextMode, Is.SameAs(continuation));
        }

        [TestCase("text")]
        [TestCase("\n \tspan")]
        public static void TryTokenize_UnmatchedResultShouldClearContinuation(string input)
        {
            using SourceReader source = new(new StringReader(input));
            LexerMode mode = new();
            mode.RegisterComposite(LayoutToken.TryTokenize, new LexerMode());

            mode.TryTokenize
            (
                new LexerState
                (
                    source,
                    new DiagnosticBag(),
                    new StringBuilderPool()
                ),
                [],
                out LexerMode nextMode
            );

            Assert.That(nextMode, Is.Null);
        }

        [Test]
        public static void Tokenize_CompositeMatchShouldPreserveOutput()
        {
            using SourceReader source = new(new StringReader("body"));
            Mock<TryTokenizeCompositeDelegate> tokenize = new(MockBehavior.Strict);
            tokenize
                .Setup(static rule => rule(It.IsAny<LexerState>(), It.IsAny<IList<Token>>()))
                .Returns
                (
                    (LexerState state, IList<Token> output) =>
                    {
                        state.Diagnostics.Add
                        (
                            new Diagnostic("TEST001", "Composite error", DiagnosticSeverity.Error)
                        );
                        TextToken.TryTokenize(state, out TextToken text);
                        output.Add(text);
                        EosToken.TryTokenize(state, output);
                        return TokenizationResult.Matched;
                    }
                );
            LexerMode mode = new LexerMode().RegisterComposite(tokenize.Object, LexerMode.Statement);

            Token[] tokens = TestLexer.Default.Tokenize(source, mode, new DiagnosticBag()).ToArray();

            // A matched composite keeps all its output, even when it also reports an error.
            Assert.That
            (
                tokens,
                Is.EqualTo
                (
                    new Token[]
                    {
                        new TextToken
                        {
                            Value = "body",
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, 5)
                            )
                        },
                        new EosToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 5),
                                new SourceLocation(1, 5)
                            )
                        }
                    }
                )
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

            _ = TestLexer.Default.Tokenize(source, mode, new DiagnosticBag()).ToArray();

            continuationRule.Verify(static tokenize => tokenize(It.IsAny<LexerState>(), It.IsAny<IList<Token>>()), Times.Once);
        }

        [Test]
        public static void Tokenize_CompositeErrorShouldDiscardOutput()
        {
            using SourceReader source = new(new StringReader("broken"));
            LexerMode mode = CreateCompositeMode(TokenizationResult.Error, new LexerMode());

            Token[] tokens = TestLexer.Default.Tokenize(source, mode, new DiagnosticBag()).ToArray();

            // The composite produced a TextToken before requesting recovery.
            Assert.That(tokens.OfType<TextToken>(), Is.Empty);
        }

        [Test]
        public static void Tokenize_CompositeErrorShouldResumeStatements()
        {
            using SourceReader source = new(new StringReader("broken\np ok"));
            LexerMode mode = CreateCompositeMode(TokenizationResult.Error, new LexerMode());

            Token[] tokens = TestLexer.Default.Tokenize(source, mode, new DiagnosticBag()).ToArray();

            // Recovery resumes with the normal statement mode, not the registered continuation.
            Assert.That(tokens.OfType<TagToken>().Single().Value, Is.EqualTo("p"));
        }

        [Test]
        public static void Tokenize_CompositeErrorShouldPreserveReportedDiagnostics()
        {
            using SourceReader source = new(new StringReader("broken"));
            DiagnosticBag diagnostics = new();
            LexerMode mode = CreateCompositeMode(TokenizationResult.Error, new LexerMode());

            _ = TestLexer.Default.Tokenize(source, mode, diagnostics).ToArray();

            Diagnostic diagnostic = diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Message, Is.EqualTo("Composite error"));
                    Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }
    }
}
