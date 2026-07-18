/********************************************************************************
* TokenTests.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;

    internal static class TokenTest
    {
        public static Token AssertTokenizes(Func<LexerState, IList<Token>, bool> tokenizer, LexerState state)
        {
            List<Token> tokens = [];

            Assert.That(tokenizer(state, tokens), Is.True);

            return tokens.Single();
        }

        public static Token[] AssertTokenizesMany(Func<LexerState, IList<Token>, bool> tokenizer, LexerState state)
        {
            List<Token> tokens = [];

            Assert.That(tokenizer(state, tokens), Is.True);

            return tokens.ToArray();
        }

        public static void AssertRejects(Func<LexerState, IList<Token>, bool> tokenizer, LexerState state)
        {
            List<Token> tokens = [];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokenizer(state, tokens), Is.False);
                    Assert.That(tokens, Is.Empty);
                }
            );
        }

        public static bool TryTokenize(Func<LexerState, IList<Token>, bool> tokenizer, LexerState state) =>
            tokenizer(state, []);
    }
}
