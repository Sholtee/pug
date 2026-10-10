/********************************************************************************
* TokenTests.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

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

            return tokens.ToArray();
        }

        protected static TToken AssertTokenizesWithError<TToken>(LexerState state, out SourceDiagnostic error) where TToken : Token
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
                    Assert.That(state.Diagnostics.Count, Is.EqualTo(1));
                }
            );

            SourceDiagnostic diagnostic = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
                    Assert.That(diagnostic.Document, Is.SameAs(state.Source.Document));
                }
            );

            error = diagnostic;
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

        protected static SourceDiagnostic AssertReportsError<TToken>(LexerState state) where TToken : Token
        {
            Assert.That(TryTokenize<TToken>(state), Is.EqualTo(TokenizationResult.Error));
            Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));

            SourceDiagnostic diagnostic = state.Diagnostics.ToReadOnlyList().Single();
            Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
            Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
            Assert.That(diagnostic.Document, Is.SameAs(state.Source.Document));
            return diagnostic;
        }

        protected static Token[] Tokenize(SourceReader source)
        {
            DiagnosticBag diagnostics = new();
            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();

            Assert.That(diagnostics.HasErrors, Is.False);
            return tokens;
        }

        protected static SourceDiagnostic AssertLexingError(SourceReader source)
        {
            DiagnosticBag diagnostics = new();
            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                    Assert.That(tokens.Any(static token => token.HasErrors), Is.True);
                }
            );

            SourceDiagnostic diagnostic = diagnostics.ToReadOnlyList().Single();
            Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
            Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
            Assert.That(diagnostic.Document, Is.SameAs(source.Document));
            Assert.That(tokens.Any(token => token.Diagnostics.Contains(diagnostic)), Is.True);
            return diagnostic;
        }

        protected static LexerState CreateStateFor(SourceReader source, int indentationOffset = 0) => new LexerState(source, new DiagnosticBag(), indentationOffset);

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
