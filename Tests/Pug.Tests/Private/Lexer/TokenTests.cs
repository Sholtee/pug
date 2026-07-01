/********************************************************************************
* TokenTests.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Linq;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;

    internal static class TokenTest
    {
        public static Token AssertTokenizes(TokenizationResult result)
        {
            Assert.That(result, Is.TypeOf<TokenizationSuccess>());

            return ((TokenizationSuccess) result).Tokens.Single();
        }

        public static Token[] AssertTokenizesMany(TokenizationResult result)
        {
            Assert.That(result, Is.TypeOf<TokenizationSuccess>());

            return ((TokenizationSuccess) result).Tokens.ToArray();
        }

        public static void AssertRejects(TokenizationResult result) =>
            Assert.That(result, Is.SameAs(TokenizationFailure.Instance));
    }
}
