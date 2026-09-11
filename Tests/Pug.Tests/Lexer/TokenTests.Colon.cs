/********************************************************************************
* TokenTests.Colon.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;

    [TestFixture]
    internal sealed class ColonTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnColonToken()
        {
            using SourceReader source = new(new StringReader(":  strong"));

            Token token = AssertTokenizes<ColonToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new ColonToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 4)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 4)));
            Assert.That(source.Read(0, 6).ToString(), Is.EqualTo("strong"));
        }

        [TestCase("")]
        [TestCase(":")]
        [TestCase(":strong")]
        [TestCase(":\tstrong")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonColonToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<ColonToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("p: ")]
        [TestCase("p: \n  span")]
        public static void Lexer_ShouldRequireAStatementAfterColon(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Assert.Throws<SourceException>(() => Lexer.Tokenize(source).ToArray());
        }

        [TestCase("p: +card()")]
        [TestCase("p: | text")]
        [TestCase("p: - Execute();")]
        [TestCase("p: if isVisible: span Visible")]
        [TestCase("if isVisible: p Visible\nelse if canRender: p Pending\nelse: p Hidden")]
        [TestCase("each (Item item) in items: p= item.Name\nelse: p Empty")]
        [TestCase("while enumerator.MoveNext(): p= enumerator.Current")]
        [TestCase("mixin card(): p Card")]
        [TestCase("+card(): p Body")]
        [TestCase("case role\n  when Role.Admin: +card()")]
        [TestCase("case role\n  default: | Guest")]
        public static void Lexer_ShouldAllowStatementBlockExpansion(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Assert.DoesNotThrow(() => Lexer.Tokenize(source).ToArray());
        }

        [TestCase("p: = value")]
        public static void Lexer_ShouldRejectUnsupportedBlockExpansionStatement(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Assert.Throws<SourceException>(() => Lexer.Tokenize(source).ToArray());
        }

        [Test]
        public static void Lexer_ShouldTreatDoctypeAsTagInBlockExpansion()
        {
            using SourceReader source = new(new StringReader("p: doctype html"));

            Assert.That(
                Lexer.Tokenize(source).Select(static token => token.GetType()),
                Is.EqualTo(new[]
                {
                    typeof(TagToken),
                    typeof(ColonToken),
                    typeof(TagToken),
                    typeof(StartTextToken),
                    typeof(TextToken),
                    typeof(EosToken)
                }));
        }
    }
}
