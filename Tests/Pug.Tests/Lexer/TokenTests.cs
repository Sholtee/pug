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
    using Internals;

    internal abstract class TokenTest
    {
        #region Private
        private delegate bool TryTokenizeDelegate(LexerState state, IList<Token> tokens);

        private static class Tokenizer<TToken> where TToken : Token
        {
            public static TryTokenizeDelegate TryTokenize { get; } = (TryTokenizeDelegate) Delegate.CreateDelegate
            (
                typeof(TryTokenizeDelegate),
                typeof(TToken).GetMethod
                (
                    "TryTokenize",
                    BindingFlags.Public | BindingFlags.Static,
                    binder: null,
                    types: [typeof(LexerState), typeof(IList<Token>)],
                    modifiers: null
                )!
            );
        }
        #endregion

        protected static SourceLocation GetLineEndLocation(SourceReader source, string input)
        {
            int lineEnd = input.IndexOfAny(['\r', '\n']);
            return source.GetLocation(lineEnd < 0 ? input.Length : lineEnd);
        }

        protected static Token AssertTokenizes<TToken>(LexerState state) where TToken : Token
        {
            List<Token> tokens = [];

            Assert.That(Tokenizer<TToken>.TryTokenize(state, tokens), Is.True);

            return tokens.Single();
        }

        protected static Token[] AssertTokenizesMany<TToken>(LexerState state) where TToken : Token
        {
            List<Token> tokens = [];

            Assert.That(Tokenizer<TToken>.TryTokenize(state, tokens), Is.True);

            return tokens.ToArray();
        }

        protected static void AssertRejects<TToken>(LexerState state) where TToken : Token
        {
            List<Token> tokens = [];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Tokenizer<TToken>.TryTokenize(state, tokens), Is.False);
                    Assert.That(tokens, Is.Empty);
                }
            );
        }

        protected static bool TryTokenize<TToken>(LexerState state) where TToken : Token =>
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
                    Assert.That(expressionToken.Start, Is.EqualTo(start));
                    Assert.That(expressionToken.End, Is.EqualTo(end));
                    Assert.That(expressionToken.Expression.ToFullString(), Is.EqualTo(expression));
                }
            );

            return expressionToken;
        }
    }
}
