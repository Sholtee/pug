/********************************************************************************
* TokenTests.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

using Moq;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    internal abstract class TokenTest
    {
        #region Private
        private static class Tokenizer<TToken> where TToken : Token
        {
            private static TryTokenizeCompositeDelegate CreateTokenizer()
            {
                MethodInfo? method = typeof(TToken).GetMethod
                (
                    "TryTokenize",
                    BindingFlags.Public | BindingFlags.Static,
                    binder: null,
                    types: [typeof(LexerState), typeof(TToken).MakeByRefType()],
                    modifiers: null
                );

                if (method is null)
                    return (TryTokenizeCompositeDelegate) Delegate.CreateDelegate
                    (
                        typeof(TryTokenizeCompositeDelegate),
                        typeof(TToken).GetMethod
                        (
                            "TryTokenize",
                            BindingFlags.Public | BindingFlags.Static,
                            binder: null,
                            types: [typeof(LexerState), typeof(IList<Token>)],
                            modifiers: null
                        )!
                    );

                TryTokenizeDelegate<TToken> tryTokenize = (TryTokenizeDelegate<TToken>) Delegate.CreateDelegate(typeof(TryTokenizeDelegate<TToken>), method);

                return (state, tokens) =>
                {
                    TokenizationResult result = tryTokenize(state, out TToken token);

                    if (result is TokenizationResult.Matched)
                        tokens.Add(token);

                    return result;
                };
            }

            public static TryTokenizeCompositeDelegate TryTokenize { get; } = CreateTokenizer();
        }
        #endregion

        protected static SourceLocation GetLineEndLocation(SourceReader source, string input)
        {
            int lineEnd = input.IndexOfAny(['\r', '\n']);
            return source.GetLocation(lineEnd < 0 ? input.Length : lineEnd);
        }

        protected static Token AssertTokenizes<TToken>(LexerState state) where TToken : Token =>
            AssertTokenizesMany<TToken>(state).Single();

        protected static Token[] AssertTokenizesMany<TToken>(LexerState state) where TToken : Token
        {
            List<Token> tokens = [];
            TokenizationResult result = Tokenizer<TToken>.TryTokenize(state, tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );

            return [.. tokens];
        }

        protected static TToken AssertTokenizesWithError<TToken>(LexerState state, out Diagnostic error) where TToken : Token
        {
            TToken token = AssertTokenizesWithErrors<TToken>(state, out Diagnostic[] errors);
            Assert.That(errors, Has.Length.EqualTo(1));
            error = errors.Single();
            return token;
        }

        protected static TToken AssertTokenizesWithErrors<TToken>(LexerState state, out Diagnostic[] errors) where TToken : Token
        {
            List<Token> tokens = [];
            TokenizationResult result = Tokenizer<TToken>.TryTokenize(state, tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
                    Assert.That(tokens, Has.Count.EqualTo(1));
                    Assert.That(tokens, Has.All.TypeOf<TToken>());
                    Assert.That(state.Diagnostics.Count, Is.GreaterThan(0));
                }
            );

            Diagnostic[] diagnostics = [.. state.Diagnostics];
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Severity), Is.All.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Origin), Is.All.EqualTo(DiagnosticOrigin.Lexer));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Document), Is.All.SameAs(state.Source.Document));
                }
            );

            errors = diagnostics;
            return (TToken) tokens.Single();
        }

        protected static void AssertRejects<TToken>(LexerState state) where TToken : Token
        {
            List<Token> tokens = [];
            SourceLocation location = state.Source.Location;
            TokenizationResult result = Tokenizer<TToken>.TryTokenize(state, tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.NoMatch));
                    Assert.That(tokens, Is.Empty);
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                    Assert.That(state.Source.Location, Is.EqualTo(location));
                }
            );
        }

        protected static Diagnostic AssertReportsError<TToken>(LexerState state) where TToken : Token
        {
            Assert.That(TryTokenize<TToken>(state), Is.EqualTo(TokenizationResult.Error));
            Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));

            Diagnostic diagnostic = state.Diagnostics.Single();
            Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Error));
            Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Lexer));
            Assert.That(diagnostic.Document, Is.SameAs(state.Source.Document));
            return diagnostic;
        }

        protected static Token[] Tokenize(SourceReader source)
        {
            DiagnosticBag diagnostics = new();
            Token[] tokens = [.. TestUtilities.TestLexer.Default.Tokenize(source, diagnostics)];

            Assert.That(diagnostics.HasErrors, Is.False);
            return tokens;
        }

        protected static Diagnostic AssertLexingError(SourceReader source)
        {
            DiagnosticBag diagnostics = new();
            Token[] tokens = [.. TestUtilities.TestLexer.Default.Tokenize(source, diagnostics)];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                }
            );

            Diagnostic diagnostic = diagnostics.Single();
            Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Error));
            Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Lexer));
            Assert.That(diagnostic.Document, Is.SameAs(source.Document));
            return diagnostic;
        }

        protected static Mock<IStringBuilderPool> CreatePool()
        {
            Mock<IStringBuilderPool> pool = new(MockBehavior.Strict);
            StringBuilder buffer = new();
            pool
                .Setup(mock => mock.Rent())
                .Returns(buffer)
                .Verifiable(Times.Once);
            pool
                .Setup(mock => mock.Return(buffer))
                .Callback(() => buffer.Clear())
                .Verifiable(Times.Once);
            return pool;
        }

        protected static Mock<TextReader> CreateFailingReader(string prefix, IOException failure)
        {
            Mock<TextReader> reader = new(MockBehavior.Strict);
            MockSequence sequence = new();
            reader
                .InSequence(sequence)
                .Setup
                (
                    mock => mock.Read
                    (
                        It.IsAny<char[]>(),
                        It.IsAny<int>(),
                        It.IsAny<int>()
                    )
                )
                .Returns
                (
                    (char[] buffer, int index, int count) =>
                    {
                        Assert.That(count, Is.GreaterThanOrEqualTo(prefix.Length));
                        prefix.CopyTo(0, buffer, index, prefix.Length);
                        return prefix.Length;
                    }
                );
            reader
                .InSequence(sequence)
                .Setup
                (
                    mock => mock.Read
                    (
                        It.IsAny<char[]>(),
                        It.IsAny<int>(),
                        It.IsAny<int>()
                    )
                )
                .Throws(failure);
            return reader;
        }

        protected static LexerState CreateStateFor(SourceReader source, int indentationOffset = 0, IStringBuilderPool? stringBuilderPool = null) => new
        (
            source,
            new DiagnosticBag(),
            stringBuilderPool ?? new StringBuilderPool(),
            indentationOffset
        );

        protected static TokenizationResult TryTokenize<TToken>(LexerState state) where TToken : Token =>
            Tokenizer<TToken>.TryTokenize(state, []);
    }

    internal abstract class ExpressionTokenTest : TokenTest
    {
        protected static TToken AssertExpressionToken<TToken>(LexerState state, SourceLocation start, SourceLocation end, string expression) where TToken : ExpressionToken
        {
            Token token = AssertTokenizes<TToken>(state);

            Assert.That(token, Is.TypeOf<TToken>());

            TToken expressionToken = (TToken) token;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expressionToken.SourceSpan.Start, Is.EqualTo(start));
                    Assert.That(expressionToken.SourceSpan.End, Is.EqualTo(end));
                    Assert.That(expressionToken.Expression.Syntax.ToFullString(), Is.EqualTo(expression));
                }
            );

            return expressionToken;
        }
    }
}
