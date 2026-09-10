/********************************************************************************
* TokenTests.Attribute.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;
    using Properties;

    [TestFixture]
    internal sealed class AttributeTokenTests : ExpressionTokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnValuelessAttributeToken()
        {
            using SourceReader source = new(new StringReader("checked disabled"));

            Token result = AssertTokenizes<AttributeToken>(new LexerState(source));

            Assert.That(result, Is.TypeOf<AttributeToken>());

            AttributeToken token = (AttributeToken) result;
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, 8)));
                    Assert.That(token.Name, Is.EqualTo("checked"));
                    Assert.That(token.Expression, Is.SameAs(CSharpSyntax.Empty));
                    Assert.That(token.MustEscape, Is.False);
                }
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 9)));
            Assert.That(source.Read(0, 8).ToString(), Is.EqualTo("disabled"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnQuotedValueWithQuotes()
        {
            const string c_input = "title=\"hello\" next";
            int tokenEnd = c_input.IndexOf(" next", StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(c_input));

            AttributeToken token = AssertExpressionToken<AttributeToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, tokenEnd + 1),
                "\"hello\""
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Name, Is.EqualTo("title"));
                    Assert.That(token.MustEscape, Is.True);
                }
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnBareExpressionValue()
        {
            const string c_expression = "GetClass(Model[0])";
            string input = $"class={c_expression} next";
            int tokenEnd = input.IndexOf(" next", StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(input));

            AttributeToken token = AssertExpressionToken<AttributeToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, tokenEnd + 1),
                c_expression
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Name, Is.EqualTo("class"));
                    Assert.That(token.MustEscape, Is.True);
                }
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnUnescapedValue()
        {
            const string c_input = "html!=content next";
            int tokenEnd = c_input.IndexOf(" next", StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(c_input));

            AttributeToken token = AssertExpressionToken<AttributeToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, tokenEnd + 1),
                "content"
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Name, Is.EqualTo("html"));
                    Assert.That(token.MustEscape, Is.False);
                }
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [TestCase("class=isEnabled ? \"active\" : \"inactive\" next", "isEnabled ? \"active\" : \"inactive\"")]
        [TestCase("class=value/* note */ next", "value/* note */")]
        [TestCase("class=[1, 2] next", "[1, 2]")]
        [TestCase("class=\"cica\" + variable next", "\"cica\" + variable")]
        [TestCase("class=await GetClassAsync() next", "await GetClassAsync()")]
        [TestCase("class=(await GetClassAsync()).Value next", "(await GetClassAsync()).Value")]
        [TestCase("class=\"value {...notSpread}\" next", "\"value {...notSpread}\"")]
        [TestCase("class=\"value {!...notSpread}\" next", "\"value {!...notSpread}\"")]
        public static void TryTokenize_ShouldReadSpacedCSharpExpression(string input, string expression)
        {
            int tokenEnd = input.IndexOf(" next", StringComparison.Ordinal);
            using SourceReader source = new(new StringReader(input));

            AttributeToken token = AssertExpressionToken<AttributeToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, tokenEnd + 1),
                expression
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Name, Is.EqualTo("class"));
                    Assert.That(token.MustEscape, Is.True);
                }
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [TestCase("attr=value {...attrs}", "{...attrs}")]
        [TestCase("attr=value {!...attrs}", "{!...attrs}")]
        public static void TryTokenize_ShouldStopBeforeAttributeSpread(string input, string remaining)
        {
            using SourceReader source = new(new StringReader(input));

            AttributeToken token = AssertExpressionToken<AttributeToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, 11),
                "value"
            );

            Assert.That(token.HasFollowingItem, Is.True);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 12)));
            Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
        }

        [Test]
        public static void TryTokenize_ShouldPreserveSpreadSyntaxInsideSingleLineComment()
        {
            const string c_input = "class=value // {...notSpread}";
            using SourceReader source = new(new StringReader(c_input));

            AttributeToken token = AssertExpressionToken<AttributeToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, c_input.Length + 1),
                "value // {...notSpread}"
            );

            Assert.That(token.HasFollowingItem, Is.False);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_input.Length + 1)));
        }

        [TestCase("title=\"unterminated", 7)]
        [TestCase("class=)", 7)]
        [TestCase("class=value;next", 12)]
        [TestCase("class=(value\n)", 13)]
        public static void TryTokenize_ShouldThrowForInvalidValue(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<AttributeToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
