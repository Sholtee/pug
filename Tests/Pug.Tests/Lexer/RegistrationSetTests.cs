/********************************************************************************
* RegistrationSetTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class RegistrationSetTests
    {
        [Test]
        public static void TryTokenize_ShouldUseTheFirstSuccessfulRegistrationAndItsContinuation()
        {
            RegistrationSet
                firstContinuation = new(),
                secondContinuation = new(),
                registrations = new RegistrationSet()
                    .Register<StartTextToken>(firstContinuation)
                    .Register<TextToken>(secondContinuation);
            SourceReader source = new(new StringReader(" text"));
            List<Token> tokens = [];

            bool success = registrations.TryTokenize(new LexerState(source), tokens, out ITokenizer nextTokenizer);

            Assert.That(success, Is.True);
            Assert.That(tokens, Is.Empty);
            Assert.That(nextTokenizer, Is.SameAs(firstContinuation));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnFailureWhenNoRegistrationMatches()
        {
            RegistrationSet registrations = new RegistrationSet()
                .Register<ClassToken>(new RegistrationSet())
                .Register<IdToken>(new RegistrationSet());
            SourceReader source = new(new StringReader("?"));
            List<Token> tokens = [];

            bool success = registrations.TryTokenize(new LexerState(source), tokens, out ITokenizer nextTokenizer);

            Assert.That(success, Is.False);
            Assert.That(tokens, Is.Empty);
            Assert.That(nextTokenizer, Is.Null);
            Assert.That(registrations.ExpectedTokenNames, Is.EqualTo(new[] { nameof(ClassToken), nameof(IdToken) }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(source.Read(0, 1).ToString(), Is.EqualTo("?"));
        }
    }
}
