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
        public static Token AssertTokenizes(TokenizationSuccess? result)
        {
            Assert.That(result, Is.Not.Null);
            Assert.That(result!.NextTokenizer, Is.Null);

            return result.Tokens.Single();
        }

        public static Token[] AssertTokenizesMany(TokenizationSuccess? result)
        {
            Assert.That(result, Is.Not.Null);
            Assert.That(result!.NextTokenizer, Is.Null);

            return result.Tokens.ToArray();
        }

        public static void AssertRejects(TokenizationSuccess? result) =>
            Assert.That(result, Is.Null);
    }
}
