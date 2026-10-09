/********************************************************************************
* TokenTests.Eos.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class EosTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldRejectWhenInputRemains()
        {
            using SourceReader source = new(new StringReader("p"));

            AssertRejects<EosToken>(CreateStateFor(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, 1).ToString(), Is.EqualTo("p"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnEosTokenAtEndOfSource()
        {
            using SourceReader source = new(new StringReader(""));

            Token token = AssertTokenizes<EosToken>(CreateStateFor(source));

            Assert.That(
                token,
                Is.EqualTo(new EosToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 1)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.EndOfSource, Is.True);
        }

        [Test]
        public static void TryTokenize_ShouldReturnOutdentTokensBeforeEosToken()
        {
            using SourceReader source = new(new StringReader(""));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);

            Token[] tokens = AssertTokenizesMany<EosToken>(state);

            // EOF outdents have no line-break prefix to consume, but each span keeps
            // the indentation column being closed.
            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new OutdentToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 4),
                            new SourceLocation(1, 5)
                        ),
                        Width = 2
                    },
                    new OutdentToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 2),
                            new SourceLocation(1, 3)
                        ),
                        Width = 0
                    },
                    new EosToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, 1)
                        )
                    }
                }));
            Assert.That(state.Indentation.CurrentIndent, Is.Zero);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.EndOfSource, Is.True);
        }
    }
}
