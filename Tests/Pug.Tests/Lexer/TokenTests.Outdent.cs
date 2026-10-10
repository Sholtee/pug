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
        [TestCase(5, 4, 8)]
        [TestCase(7, 4, 8)]
        public static void TryTokenize_ShouldReportInconsistentIndentation(int indents, int lowerIndent, int upperIndent)
        {
            SourceDocument document = new("template", "template.pug");
            using SourceReader source = new(new StringReader($"div\r\n{new string(' ', indents)}span"), document);
            source.Consume(3);
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.PushIndent(8);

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
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 4)));
                }
            );
        }

        [TestCase(1)]
        [TestCase(3)]
        public static void TryTokenize_ShouldPreserveStateAtInconsistentLevel(int indents)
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
                    Assert.That(tokens, Is.Empty);
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(4));
                    Assert.That(state.Indentation.NextIndent, Is.EqualTo(2));
                    Assert.That(state.Indentation.ContainsIndent(0), Is.True);
                    Assert.That(state.Indentation.IndentCharacter, Is.Null);
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldPreserveEarlierTokensAtInconsistentLevel()
        {
            using SourceReader source = new(new StringReader("\n span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.PushIndent(8);
            IndentToken previous = new()
            {
                SourceSpan = new(null, new SourceLocation(1, 1), new SourceLocation(1, 2)),
                Width = 8
            };
            List<Token> tokens = [previous];

            TokenizationResult result = OutdentToken.TryTokenize(state, tokens, new LineIndentation(1, 1, ' '));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Error));
                    Assert.That(tokens, Has.Count.EqualTo(1));
                    Assert.That(tokens[0], Is.SameAs(previous));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldCloseAllRequiredLevelsAfterRejectedOutdent()
        {
            using SourceReader source = new(new StringReader("\n span\n  strong"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.PushIndent(8);
            List<Token> tokens = [];

            Assert.That(OutdentToken.TryTokenize(state, tokens, new LineIndentation(1, 1, ' ')), Is.EqualTo(TokenizationResult.Error));
            source.Consume("\n span".Length);

            TokenizationResult result = OutdentToken.TryTokenize(state, tokens, new LineIndentation(1, 2, ' '));
            Token[] expected =
            [
                new OutdentToken
                {
                    SourceSpan = new(null, new SourceLocation(3, 8), new SourceLocation(3, 9)),
                    Width = 4
                },
                new OutdentToken
                {
                    SourceSpan = new(null, new SourceLocation(3, 4), new SourceLocation(3, 5)),
                    Width = 2
                }
            ];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
                    Assert.That(tokens, Is.EqualTo(expected));
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
                    Assert.That(state.Indentation.NextIndent, Is.Zero);
                    Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(' '));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(3, 3)));
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldLeaveAllLevelsForEndOfSourceAfterRejectedOutdent()
        {
            using SourceReader source = new(new StringReader("\n span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.PushIndent(8);
            List<Token> tokens = [];

            Assert.That(OutdentToken.TryTokenize(state, tokens, new LineIndentation(1, 1, ' ')), Is.EqualTo(TokenizationResult.Error));
            source.Consume("\n span".Length);

            TokenizationResult result = EosToken.TryTokenize(state, tokens);
            Token[] expected =
            [
                new OutdentToken
                {
                    SourceSpan = new(null, new SourceLocation(2, 8), new SourceLocation(2, 9)),
                    Width = 4
                },
                new OutdentToken
                {
                    SourceSpan = new(null, new SourceLocation(2, 4), new SourceLocation(2, 5)),
                    Width = 2
                },
                new OutdentToken
                {
                    SourceSpan = new(null, new SourceLocation(2, 2), new SourceLocation(2, 3)),
                    Width = 0
                },
                new EosToken
                {
                    SourceSpan = new(null, new SourceLocation(2, 6), new SourceLocation(2, 6))
                }
            ];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
                    Assert.That(tokens, Is.EqualTo(expected));
                    Assert.That(state.Indentation.CurrentIndent, Is.Zero);
                    Assert.That(state.Indentation.IndentCharacter, Is.Null);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
        }
    }
}
