/********************************************************************************
* TokenTests.Outdent.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class OutdentTokenTests : TokenTest
    {
        [TestCase(2)]
        [TestCase(4)]
        public static void TryTokenize_ShouldRejectNonDecreasingIndentation(int indents)
        {
            using SourceReader source = new(new StringReader($"\n{new string(' ', indents)}span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            List<Token> tokens = [];

            TokenizationResult result = OutdentToken.TryTokenize(state, tokens, new LineIndentation(1, indents, ' '));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.NoMatch));
                    Assert.That(tokens, Is.Empty);
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldCloseOneLevel()
        {
            using SourceReader source = new(new StringReader("\n  span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);

            Token token = AssertTokenizes<LayoutToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new OutdentToken
                        {
                            SourceSpan = new(null, new SourceLocation(2, 4), new SourceLocation(2, 5)),
                            Width = 2
                        })
                    );
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 3)));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldCloseMultipleLevels()
        {
            using SourceReader source = new(new StringReader("\nspan"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);

            Token[] tokens = AssertTokenizesMany<LayoutToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        tokens,
                        Is.EqualTo(new Token[]
                        {
                            new OutdentToken
                            {
                                SourceSpan = new(null, new SourceLocation(2, 4), new SourceLocation(2, 5)),
                                Width = 2
                            },
                            new OutdentToken
                            {
                                SourceSpan = new(null, new SourceLocation(2, 2), new SourceLocation(2, 3)),
                                Width = 0
                            }
                        })
                    );
                    Assert.That(state.Indentation.CurrentIndent, Is.Zero);
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldApplyOffsetToTokenWidth()
        {
            using SourceReader source = new(new StringReader("\n  span"));
            LexerState state = new(source, new(), indentationOffset: 4);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);

            OutdentToken token = (OutdentToken) AssertTokenizes<LayoutToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Width, Is.EqualTo(6));
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(2, 4), new SourceLocation(2, 5))));
                }
            );
        }

        [TestCase(1, 0, 2)]
        [TestCase(3, 2, 4)]
        public static void TryTokenize_ShouldReportInconsistentIndentation(int indents, int lowerIndent, int upperIndent)
        {
            using SourceReader source = new(new StringReader($"\n{new string(' ', indents)}span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);

            SourceDiagnostic error = AssertReportsError<LayoutToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        error.Message,
                        Is.EqualTo(string.Format(Resources.Culture, Resources.IndentToken_InconsistentIndentation, lowerIndent, upperIndent))
                    );
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, indents + 1)));
                }
            );
        }

        [TestCase(1, 2, 1)]
        [TestCase(3, 4, 0)]
        public static void TryTokenize_ShouldStopAtInconsistentLevel(int indents, int remainingIndent, int emittedCount)
        {
            using SourceReader source = new(new StringReader($"\n{new string(' ', indents)}span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            List<Token> tokens = [];

            TokenizationResult result = OutdentToken.TryTokenize(state, tokens, new LineIndentation(1, indents, ' '));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Error));
                    Assert.That(tokens, Has.Count.EqualTo(emittedCount));
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(remainingIndent));
                    Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(' '));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, indents + 1)));
                }
            );
        }
    }
}
