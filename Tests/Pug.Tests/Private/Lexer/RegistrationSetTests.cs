/********************************************************************************
* RegistrationSetTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Tests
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

            TokenizationResult result = registrations.TryTokenize(new LexerState(source));

            Assert.That(result, Is.TypeOf<TokenizationSuccess>());
            TokenizationSuccess success = (TokenizationSuccess) result;
            Assert.That(success, Is.Not.SameAs(TokenizationSuccess.Empty));
            Assert.That(success.Tokens, Is.Empty);
            Assert.That(success.Next, Is.SameAs(firstContinuation));
            Assert.That(TokenizationSuccess.Empty.Next, Is.Null);
            Assert.That(source.Location, Is.EqualTo(new Location(1, 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [Test]
        public static void TryTokenize_ShouldDiscardModeStateWhenContinuationChanges()
        {
            RegistrationSet
                continuation = new(),
                registrations = new RegistrationSet()
                    .Register<EosToken>(continuation);

            LexerState state = new(new SourceReader(new StringReader(string.Empty)))
            {
                ModeState = new object()
            };

            TokenizationResult result = registrations.TryTokenize(state);

            Assert.That(result, Is.TypeOf<TokenizationSuccess>());
            Assert.That(state.ModeState, Is.Null);
        }

        [Test]
        public static void TryTokenize_ShouldPreserveModeStateWhenContinuationDoesNotChange()
        {
            object modeState = new();
            RegistrationSet registrations = new();
            registrations.Register<EosToken>(registrations);
            LexerState state = new(new SourceReader(new StringReader(string.Empty)))
            {
                ModeState = modeState
            };

            TokenizationResult result = registrations.TryTokenize(state);

            Assert.That(result, Is.TypeOf<TokenizationSuccess>());
            Assert.That(state.ModeState, Is.SameAs(modeState));
        }

        [Test]
        public static void TryTokenize_ShouldReturnFailureWhenNoRegistrationMatches()
        {
            RegistrationSet registrations = new RegistrationSet()
                .Register<ClassToken>(new RegistrationSet())
                .Register<IdToken>(new RegistrationSet());
            SourceReader source = new(new StringReader("?"));

            TokenizationResult result = registrations.TryTokenize(new LexerState(source));

            Assert.That(result, Is.TypeOf<TokenizationFailure>());
            Assert.That(result, Has.Property("ExpectedTokenNames").EqualTo(new[] { nameof(ClassToken), nameof(IdToken) }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(source.Read(0, 1).ToString(), Is.EqualTo("?"));
        }
    }
}
