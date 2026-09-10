/********************************************************************************
* TokenTests.AttributeSpread.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;
    using Properties;

    [TestFixture]
    internal sealed class AttributeSpreadTokenTests : ExpressionTokenTest
    {
        [TestCase("{...attrs}", true)]
        [TestCase("{!...attrs}", false)]
        public static void TryTokenize_ShouldReturnAttributeSpreadToken(string input, bool mustEscape)
        {
            using SourceReader source = new(new StringReader(input + " next"));

            AttributeSpreadToken token = AssertExpressionToken<AttributeSpreadToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                "attrs"
            );
            Assert.That(token.HasFollowingItem, Is.True);
            Assert.That(token.MustEscape, Is.EqualTo(mustEscape));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [TestCase("{...attrs}", true)]
        [TestCase("{!...attrs}", false)]
        public static void TryTokenize_ShouldRecognizeClosingAttributeList(string input, bool mustEscape)
        {
            using SourceReader source = new(new StringReader(input + ")"));

            AttributeSpreadToken token = AssertExpressionToken<AttributeSpreadToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                "attrs"
            );
            Assert.That(token.HasFollowingItem, Is.False);
            Assert.That(token.MustEscape, Is.EqualTo(mustEscape));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(')'));
        }

        [Test]
        public static void TryTokenize_ShouldHandleObjectCreationExpression()
        {
            const string c_value = "new Dictionary<object, object>() { [\"attr-2\"] = \"bar)\", ['x'] = '(' }";
            string input = $"{{...{c_value}}}";

            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<AttributeSpreadToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                c_value
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldRejectLineBreaksInCSharpExpression_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldRejectLineBreaksInCSharpExpression_WithCrLf")]
        public static void TryTokenize_ShouldRejectLineBreaksInCSharpExpression(string lineBreak)
        {
            string value =
                "{...GetAttributes(" + lineBreak +
                "    new Dictionary<string, object?>()" + lineBreak +
                ")}";

            string input = value;
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<AttributeSpreadToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(GetLineEndLocation(source, input)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{attrs}")]
        [TestCase("{..attrs}")]
        [TestCase("{!attrs}")]
        [TestCase("@attrs")]
        [TestCase("attrs")]
        [TestCase("text{...attrs}")]
        public static void TryTokenize_ShouldRejectNonAttributeSpreadToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<AttributeSpreadToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("{...}", 5)]
        [TestCase("{!...}", 6)]
        [TestCase("{...value;next}", 10)]
        [TestCase("{...attrs}x", 11)]
        public static void TryTokenize_ShouldThrowForInvalidExpression(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<AttributeSpreadToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("div({...first} {!...second})")]
        [TestCase("div({...first}, {!...second})")]
        [TestCase("p #[span({...first} {!...second})]")]
        public static void Lexer_ShouldAllowMultipleAttributeSpreads(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AttributeSpreadToken[] spreads = Lexer
                .Tokenize(source)
                .OfType<AttributeSpreadToken>()
                .ToArray();

            Assert.That(spreads, Has.Length.EqualTo(2));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(spreads[0].Expression.Syntax.ToFullString(), Is.EqualTo("first"));
                    Assert.That(spreads[0].HasFollowingItem, Is.True);
                    Assert.That(spreads[0].MustEscape, Is.True);
                    Assert.That(spreads[1].Expression.Syntax.ToFullString(), Is.EqualTo("second"));
                    Assert.That(spreads[1].HasFollowingItem, Is.False);
                    Assert.That(spreads[1].MustEscape, Is.False);
                }
            );
        }

        [Test]
        public static void Lexer_ShouldPreserveAttributeItemOrder()
        {
            using SourceReader source = new(new StringReader("div(first=one {...firstSpread} second=two, {!...secondSpread})"));

            Token[] attributes = Lexer
                .Tokenize(source)
                .Where(static token => token is AttributeToken or AttributeSpreadToken)
                .ToArray();

            Assert.That(attributes, Has.Length.EqualTo(4));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(((AttributeToken) attributes[0]).Expression?.Syntax.ToFullString(), Is.EqualTo("one"));
                    Assert.That(((AttributeSpreadToken) attributes[1]).Expression.Syntax.ToFullString(), Is.EqualTo("firstSpread"));
                    Assert.That(((AttributeToken) attributes[2]).Expression?.Syntax.ToFullString(), Is.EqualTo("two"));
                    Assert.That(((AttributeSpreadToken) attributes[3]).Expression.Syntax.ToFullString(), Is.EqualTo("secondSpread"));
                }
            );
        }

        [TestCase("button(@click=\"handleClick\")", "@click")]
        [TestCase("form(@submit.prevent)", "@submit.prevent")]
        [TestCase("component(@[event]=\"handler\")", "@[event]")]
        [TestCase("template(#default)", "#default")]
        [TestCase("template(#[dynamicSlot])", "#[dynamicSlot]")]
        [TestCase("component(:[attribute]=value)", ":[attribute]")]
        public static void Lexer_ShouldPreserveFrameworkAttributeNames(string input, string expectedName)
        {
            using SourceReader source = new(new StringReader(input));

            Token[] tokens = Lexer.Tokenize(source).ToArray();

            Assert.That(tokens, Has.None.InstanceOf<AttributeSpreadToken>());
            Assert.That(tokens.OfType<AttributeToken>().Single().Name, Is.EqualTo(expectedName));
        }
    }
}
