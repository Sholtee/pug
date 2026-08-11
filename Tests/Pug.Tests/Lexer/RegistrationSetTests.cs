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
                    .Register<TagInterpolationTextToken>(secondContinuation);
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
        public static void Register_ShouldConfigureNewContinuation()
        {
            RegistrationSet finalContinuation = new();
            RegistrationSet registrations = new RegistrationSet()
                .Register<StartTextToken>
                (
                    next => next.Register<TagInterpolationTextToken>(finalContinuation)
                );
            using SourceReader source = new(new StringReader(" text"));
            List<Token> tokens = [];

            bool firstSuccess = registrations.TryTokenize(new LexerState(source), tokens, out ILexerMode nextMode);
            bool secondSuccess = nextMode.TryTokenize(new LexerState(source), tokens, out ILexerMode finalMode);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(firstSuccess, Is.True);
                    Assert.That(secondSuccess, Is.True);
                    Assert.That(tokens, Has.Count.EqualTo(2));
                    Assert.That(tokens[0], Is.TypeOf<StartTextToken>());
                    Assert.That(tokens[1], Is.TypeOf<TagInterpolationTextToken>());
                    Assert.That(finalMode, Is.SameAs(finalContinuation));
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                }
            );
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
