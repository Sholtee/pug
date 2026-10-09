/********************************************************************************
* TokenTests.Outdent.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Pug.Properties;

    [TestFixture]
    internal sealed class OutdentTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldRejectSameIndentation()
        {
            using SourceReader source = new(new StringReader("\nspan"));
            LexerState state = CreateStateFor(source);
            Token[] tokens = [];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(OutdentToken.TryTokenize(state, tokens, new LineIndentation(1, 0, null)), Is.EqualTo(TokenizationResult.NoMatch));
                    Assert.That(tokens, Is.Empty);
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldReturnOutdentTokenForPreviousIndentation()
        {
            using SourceReader source = new(new StringReader("\n  span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);

            Token[] tokens = AssertTokenizesMany<LayoutToken>(state);

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new OutdentToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(2, 4),
                            new SourceLocation(2, 5)
                        ),
                        Width = 2
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 3)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnMultipleOutdentTokensForMultipleClosedIndentations()
        {
            using SourceReader source = new(new StringReader("\nspan"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);

            Token[] tokens = AssertTokenizesMany<LayoutToken>(state);

            // Each outdent marks one indentation column being closed.
            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new OutdentToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(2, 4),
                            new SourceLocation(2, 5)
                        ),
                        Width = 2
                    },
                    new OutdentToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(2, 2),
                            new SourceLocation(2, 3)
                        ),
                        Width = 0
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
        }

        [Test]
        public static void TryTokenize_ShouldReportErrorForInconsistentIndentation()
        {
            using SourceReader source = new(new StringReader("\n  span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(4);
            Token[] tokens = [];

            TokenizationResult result = OutdentToken.TryTokenize(state, tokens, new LineIndentation(1, 2, ' '));

            Assert.That(result, Is.EqualTo(TokenizationResult.Error));
            Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        error.Message,
                        Is.EqualTo(string.Format(Resources.Culture, Resources.IndentToken_InconsistentIndentation, 0, 4))
                    );
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(tokens, Is.Empty);
                    Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(' '));
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(4));
                    Assert.That(state.Indentation.NextIndent, Is.Zero);
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
                }
            );
        }
    }
}
