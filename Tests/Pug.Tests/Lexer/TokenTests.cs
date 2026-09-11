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
                    if (!tryTokenize(state, out TToken token))
                        return false;

                    tokens.Add(token);
                    return true;
                };
            }

            public static TryTokenizeCompositeDelegate TryTokenize { get; } = CreateTokenizer();
        }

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
                    Assert.That(expressionToken.SourceSpan.Start, Is.EqualTo(start));
                    Assert.That(expressionToken.SourceSpan.End, Is.EqualTo(end));
                    Assert.That(expressionToken.Expression.Syntax.ToFullString(), Is.EqualTo(expression));
                }
            );

            return expressionToken;
        }
    }
}
