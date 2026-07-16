/********************************************************************************
* RegistrationSetTests.cs                                                      *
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
            RegistrationSet firstContinuation = new();
            RegistrationSet secondContinuation = new();
            RegistrationSet registrations = new RegistrationSet()
                .Register<StartTextToken>(firstContinuation)
                .Register<TextToken>(secondContinuation);
            SourceReader source = new(new StringReader(" text"));

            bool matched = registrations.TryTokenize
            (
                new LexerState(source),
                out TokenizationSuccess? success,
                out RegistrationSet? continuation
            );

            Assert.That(matched, Is.True);
            Assert.That(success!.Tokens, Is.Empty);
            Assert.That(continuation, Is.SameAs(firstContinuation));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
            Assert.That
            (
                registrations.ExpectedTokenNames,
                Is.EqualTo(new[] { nameof(StartTextToken), nameof(TextToken) })
            );
        }

        [Test]
        public static void TryTokenize_ShouldReturnFalseWhenNoRegistrationMatches()
        {
            RegistrationSet registrations = new RegistrationSet()
                .Register<ClassToken>(new RegistrationSet())
                .Register<IdToken>(new RegistrationSet());
            SourceReader source = new(new StringReader("?"));

            bool matched = registrations.TryTokenize
            (
                new LexerState(source),
                out TokenizationSuccess? success,
                out RegistrationSet? continuation
            );

            Assert.That(matched, Is.False);
            Assert.That(success, Is.Null);
            Assert.That(continuation, Is.Null);
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(source.Read(0, 1).ToString(), Is.EqualTo("?"));
        }

        [Test]
        public static void Include_ShouldAppendAnOrderedSnapshot()
        {
            RegistrationSet includedContinuation = new();
            RegistrationSet included = new RegistrationSet()
                .Register<EosToken>(includedContinuation)
                .Register<LayoutToken>(includedContinuation, LayoutToken.ExpectedTokenNames);
            RegistrationSet registrations = new RegistrationSet()
                .Register<ClassToken>(new RegistrationSet())
                .Include(included)
                .Register<IdToken>(new RegistrationSet());

            included.Register<DotToken>(includedContinuation);

            Assert.That
            (
                registrations.ExpectedTokenNames,
                Is.EqualTo
                (
                    new[]
                    {
                        nameof(ClassToken),
                        nameof(EosToken),
                        nameof(IndentToken),
                        nameof(NewlineToken),
                        nameof(OutdentToken),
                        nameof(IdToken)
                    }
                )
            );

            SourceReader source = new(new StringReader(string.Empty));
            Assert.That
            (
                registrations.TryTokenize
                (
                    new LexerState(source),
                    out _,
                    out RegistrationSet? continuation
                ),
                Is.True
            );
            Assert.That(continuation, Is.SameAs(includedContinuation));
        }

        [Test]
        public static void Register_ShouldAllowSelfReferentialContinuations()
        {
            RegistrationSet registrations = new();
            registrations.Register<TextInterpolationToken>(registrations);
            SourceReader source = new(new StringReader("#{name}"));

            Assert.That
            (
                registrations.TryTokenize
                (
                    new LexerState(source),
                    out _,
                    out RegistrationSet? continuation
                ),
                Is.True
            );
            Assert.That(continuation, Is.SameAs(registrations));
        }
    }
}
