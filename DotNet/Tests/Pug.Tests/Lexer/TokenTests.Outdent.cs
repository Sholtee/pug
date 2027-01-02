/********************************************************************************
* TokenTests.Outdent.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Linq;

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
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(2, 3),
                                new SourceLocation(2, 3)
                            ),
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

            SourceSpan boundary = new(null, new SourceLocation(2, 1), new SourceLocation(2, 1));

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
                                SourceSpan = boundary,
                                Width = 2
                            },
                            new OutdentToken
                            {
                                SourceSpan = boundary,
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
            LexerState state = new
            (
                source,
                new DiagnosticBag(),
                new StringBuilderPool(),
                indentationOffset: 4
            );
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);

            OutdentToken token = (OutdentToken) AssertTokenizes<LayoutToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Width, Is.EqualTo(6));
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(2, 3), new SourceLocation(2, 3))));
                }
            );
        }

        [Test]
        public static void CloseTo_ShouldCloseLevelsAboveTargetAtOneSourcePosition()
        {
            using SourceReader source = new(new StringReader("\n  p"));
            source.Consume(3);
            LexerState state = CreateStateFor(source, indentationOffset: 4);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.PushIndent(8);
            List<Token> tokens = [];

            OutdentToken.CloseTo(state, tokens, targetIndent: 2);

            SourceSpan boundary = new(null, new SourceLocation(2, 3), new SourceLocation(2, 3));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        tokens.Cast<OutdentToken>().Select(static token => (token.Width, token.SourceSpan)),
                        Is.EqualTo(new[] { (8, boundary), (6, boundary) })
                    );
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
                    Assert.That(source.Location, Is.EqualTo(boundary.Start));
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

            Diagnostic error = AssertReportsError<LayoutToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        error.Message,
                        Is.EqualTo(string.Format(Resources.Culture, Resources.IndentToken_InconsistentIndentation, lowerIndent, upperIndent))
                    );
                    Assert.That(error.Code, Is.EqualTo("PUG003"));
                    // Point at the invalid indentation on the next line, including its CRLF prefix.
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, indents + 1)));
                    Assert.That(error.Document, Is.SameAs(document));
                }
            );
        }

        [TestCase(1, null)]
        [TestCase(3, null)]
        [TestCase(1, ' ')]
        [TestCase(3, ' ')]
        public static void TryTokenize_InvalidOutdentShouldPreserveState(int indents, char? indentCharacter)
        {
            using SourceReader source = new(new StringReader($"\n{new string(' ', indents)}span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.IndentCharacter = indentCharacter;
            List<Token> tokens = [];

            TokenizationResult result = OutdentToken.TryTokenize(state, tokens, new LineIndentation(1, indents, ' '));

            Assert.That(result, Is.EqualTo(TokenizationResult.Error));
            Assert.Multiple
            (
                () =>
                {
                    // Rejection must happen before popping blocks, selecting indentation style, or consuming source.
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(4));
                    Assert.That(state.Indentation.NextIndent, Is.EqualTo(2));
                    Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(indentCharacter));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [Test]
        public static void TryTokenize_InvalidOutdentShouldPreserveTokens()
        {
            using SourceReader source = new(new StringReader("\n span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            IndentToken previous = new()
            {
                SourceSpan = default,
                Width = 4
            };
            List<Token> tokens = [previous];

            OutdentToken.TryTokenize(state, tokens, new LineIndentation(1, 1, ' '));

            Assert.That(tokens, Has.Count.EqualTo(1));
            Assert.That(tokens[0], Is.SameAs(previous));
        }

        [Test]
        public static void TryTokenize_ShouldCloseLevelsAfterRejectedOutdent()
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

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
                    // The rejected outdent must leave both levels available for the next valid outdent.
                    Assert.That(tokens.Cast<OutdentToken>().Select(token => token.Width), Is.EqualTo(new[] { 4, 2 }));
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
                }
            );
        }

        [Test]
        public static void Eos_ShouldCloseLevelsAfterRejectedOutdent()
        {
            using SourceReader source = new(new StringReader("\n span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.PushIndent(8);
            List<Token> tokens = [];

            Assert.That(OutdentToken.TryTokenize(state, tokens, new LineIndentation(1, 1, ' ')), Is.EqualTo(TokenizationResult.Error));
            source.Consume("\n span".Length);

            EosToken.TryTokenize(state, tokens);

            Assert.That(tokens[^1], Is.TypeOf<EosToken>());
            Assert.Multiple
            (
                () =>
                {
                    // End of source must still close every level that preceded the rejected outdent.
                    Assert.That(tokens.Take(tokens.Count - 1).Cast<OutdentToken>().Select(token => token.Width), Is.EqualTo(new[] { 4, 2, 0 }));
                    Assert.That(state.Indentation.CurrentIndent, Is.Zero);
                }
            );
        }
    }
}
