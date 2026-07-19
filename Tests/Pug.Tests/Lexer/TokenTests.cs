/********************************************************************************
* TokenTests.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;

    internal static class TokenTest
    {
        public static SourceLocation GetLineEndLocation(SourceReader source, string input)
        {
            int lineEnd = input.IndexOfAny(['\r', '\n']);
            return source.GetLocation(lineEnd < 0 ? input.Length : lineEnd);
        }

        public static Token AssertTokenizes(Func<LexerState, IList<Token>, bool> tryTokenize, LexerState state)
        {
            List<Token> tokens = [];

            Assert.That(tryTokenize(state, tokens), Is.True);

            return tokens.Single();
        }

        public static Token[] AssertTokenizesMany(Func<LexerState, IList<Token>, bool> tryTokenize, LexerState state)
        {
            List<Token> tokens = [];

            Assert.That(tryTokenize(state, tokens), Is.True);

            return tokens.ToArray();
        }

        public static void AssertRejects(Func<LexerState, IList<Token>, bool> tryTokenize, LexerState state)
        {
            List<Token> tokens = [];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tryTokenize(state, tokens), Is.False);
                    Assert.That(tokens, Is.Empty);
                }
            );
        }

        public static bool TryTokenize(Func<LexerState, IList<Token>, bool> tryTokenize, LexerState state) =>
            tryTokenize(state, []);
    }
}
