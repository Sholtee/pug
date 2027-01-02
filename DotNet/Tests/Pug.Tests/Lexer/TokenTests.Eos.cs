/********************************************************************************
* TokenTests.Eos.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class EosTokenTests : TokenTest
    {
        [TestCase("p")]
        [TestCase(" ")]
        [TestCase("\n")]
        public static void TryTokenize_ShouldRejectRemainingInput(string input)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);

            AssertRejects<EosToken>(state);

            Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
        }

        [TestCase("", 1, 1)]
        [TestCase("p\n  span", 2, 7)]
        public static void TryTokenize_ShouldReturnEosAtCurrentLocation(string input, int line, int column)
        {
            SourceDocument document = new("template.pug", "templates/template.pug");
            using SourceReader source = new(new StringReader(input), document);
            source.Consume(input.Length);

            Token token = AssertTokenizes<EosToken>(CreateStateFor(source));

            Assert.That
            (
                token,
                Is.EqualTo(new EosToken
                {
                    SourceSpan = new SourceSpan
                    (
                        document,
                        new SourceLocation(line, column),
                        new SourceLocation(line, column)
                    )
                })
            );
        }

        [TestCase(0)]
        [TestCase(6)]
        public static void TryTokenize_ShouldCloseIndentationBeforeEos(int indentationOffset)
        {
            SourceDocument document = new("template.pug", "templates/template.pug");
            using SourceReader source = new(new StringReader("p\n    span"), document);
            source.Consume(10);
            LexerState state = CreateStateFor(source, indentationOffset);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);

            Token[] tokens = AssertTokenizesMany<EosToken>(state);

            SourceSpan end = new(document, new SourceLocation(2, 9), new SourceLocation(2, 9));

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
                                SourceSpan = end,
                                Width = indentationOffset + 2
                            },
                            new OutdentToken
                            {
                                SourceSpan = end,
                                Width = indentationOffset
                            },
                            new EosToken
                            {
                                SourceSpan = end
                            }
                        })
                    );
                    Assert.That(state.Indentation.CurrentIndent, Is.Zero);
                }
            );
        }
    }
}
