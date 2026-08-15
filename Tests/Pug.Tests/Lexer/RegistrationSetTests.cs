/********************************************************************************
* RegistrationSetTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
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
            using SourceReader source = new(new StringReader(" text"));
            List<Token> tokens = [];

            bool success = registrations.TryTokenize(new LexerState(source), tokens, out ILexerMode nextMode);

            Assert.That(success, Is.True);
            Assert.That(tokens, Has.Count.EqualTo(1));
            Assert.That(tokens[0], Is.TypeOf<StartTextToken>());
            Assert.That(nextMode, Is.SameAs(firstContinuation));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [Test]
        public static void ExpectedTokenNames_ShouldSortAndRemoveDuplicatesFromIncludedRegistrations()
        {
            RegistrationSet continuation = new();
            RegistrationSet included = new RegistrationSet()
                .Register<IdToken>(continuation)
                .Register<ClassToken>(continuation);
            RegistrationSet registrations = new RegistrationSet()
                .Register<IdToken>(continuation)
                .Include(included)
                .Register<ClassToken>(continuation);

            Assert.That(registrations.ExpectedTokenNames, Is.EqualTo(new[] { nameof(ClassToken), nameof(IdToken) }));
        }

        [Test]
        public static void TryTokenize_ShouldReturnFailureWhenNoRegistrationMatches()
        {
            RegistrationSet registrations = new RegistrationSet()
                .Register<ClassToken>(new RegistrationSet())
                .Register<IdToken>(new RegistrationSet());
            using SourceReader source = new(new StringReader("?"));
            List<Token> tokens = [];

            bool success = registrations.TryTokenize(new LexerState(source), tokens, out ILexerMode nextMode);

            Assert.That(success, Is.False);
            Assert.That(tokens, Is.Empty);
            Assert.That(nextMode, Is.Null);
            Assert.That(registrations.ExpectedTokenNames, Is.EqualTo(new[] { nameof(ClassToken), nameof(IdToken) }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, 1).ToString(), Is.EqualTo("?"));
        }
    }
}
