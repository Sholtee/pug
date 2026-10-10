/********************************************************************************
* TokenTests.Attribute.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class AttributeTokenTests : ExpressionTokenTest
    {
        [TestCase("")]
        [TestCase(" \t\r\n")]
        [TestCase(")")]
        [TestCase(",")]
        [TestCase("=value")]
        [TestCase("!=value")]
        [TestCase("!")]
        [TestCase(" \t)")]
        public static void TryTokenize_ShouldRejectMissingName(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<AttributeToken>(CreateStateFor(source));
        }

        [TestCase("checked")]
        [TestCase("data-value")]
        [TestCase("xml:lang")]
        [TestCase("@click")]
        [TestCase("@submit.prevent")]
        [TestCase("@[event]")]
        [TestCase("#default")]
        [TestCase("#[dynamicSlot]")]
        [TestCase(":[attribute]")]
        public static void TryTokenize_ShouldReadValuelessAttribute(string name)
        {
            using SourceReader source = new(new StringReader(name));

            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Name, Is.EqualTo(name));
                    Assert.That(token.Expression, Is.SameAs(CSharpSyntax.Empty));
                    Assert.That(token.MustEscape, Is.False);
                }
            );
        }

        [TestCase("\"hello\"")]
        [TestCase("GetClass(Model[0])")]
        [TestCase("isEnabled ? \"active\" : \"inactive\"")]
        [TestCase("value/* note */")]
        [TestCase("[1, 2]")]
        [TestCase("\"cica\" + variable")]
        [TestCase("await GetClassAsync()")]
        [TestCase("(await GetClassAsync()).Value")]
        public static void TryTokenize_ShouldReadExpression(string expression)
        {
            string input = $"class={expression} next";
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<AttributeToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, 7 + expression.Length),
                expression
            );
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [TestCase("=", true)]
        [TestCase("!=", false)]
        public static void TryTokenize_ShouldSetEscaping(string assignment, bool mustEscape)
        {
            using SourceReader source = new(new StringReader($"html{assignment}content"));

            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            Assert.That(token.MustEscape, Is.EqualTo(mustEscape));
        }

        [TestCase("=")]
        [TestCase("!=")]
        public static void TryTokenize_ShouldAllowAssignmentWhitespace(string assignment)
        {
            string input = $" \tclass \t{assignment} \tvalue";
            using SourceReader source = new(new StringReader(input));

            AttributeToken token = AssertExpressionToken<AttributeToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 3),
                new SourceLocation(1, input.Length + 1),
                "value"
            );

            Assert.That(token.Name, Is.EqualTo("class"));
        }

        [TestCase("checked", "checked", "")]
        [TestCase("checked)", "checked", ")")]
        [TestCase("checked disabled", "checked", "disabled")]
        [TestCase("checked,disabled", "checked", "disabled")]
        [TestCase("checked \t, disabled", "checked", " disabled")]
        [TestCase("class=value", "class=value", "")]
        [TestCase("class=value)", "class=value", ")")]
        [TestCase("class=value next", "class=value", "next")]
        [TestCase("class=value,next", "class=value", "next")]
        [TestCase("class=value \t, next", "class=value", " next")]
        public static void TryTokenize_ShouldConsumeSeparators(string input, string tokenText, string remaining)
        {
            using SourceReader source = new(new StringReader(input));

            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, tokenText.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length - remaining.Length + 1)));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [TestCase("checked", false)]
        [TestCase("checked \t", false)]
        [TestCase("checked)", false)]
        [TestCase("checked, \t)", false)]
        [TestCase("checked disabled", true)]
        [TestCase("checked, disabled", true)]
        [TestCase("checked !", true)]
        [TestCase("class=value", false)]
        [TestCase("class=value)", false)]
        [TestCase("class=value, \t)", false)]
        [TestCase("class=value next", true)]
        [TestCase("class=value, next", true)]
        public static void TryTokenize_ShouldDetectFollowingItem(string input, bool expected)
        {
            using SourceReader source = new(new StringReader(input));

            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            Assert.That(token.HasFollowingItem, Is.EqualTo(expected));
        }

        [TestCase("{...attrs}")]
        [TestCase("{!...attrs}")]
        public static void TryTokenize_ShouldStopBeforeSpread(string remaining)
        {
            using SourceReader source = new(new StringReader($"attr=value {remaining}"));

            AttributeToken token = AssertExpressionToken<AttributeToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, 11),
                "value"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.HasFollowingItem, Is.True);
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 12)));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [TestCase("\"value {...notSpread}\"")]
        [TestCase("\"value {!...notSpread}\"")]
        [TestCase("value // {...notSpread}")]
        [TestCase("value // {!...notSpread}")]
        [TestCase("value /* {...notSpread} */")]
        [TestCase("value /* {!...notSpread} */")]
        public static void TryTokenize_ShouldPreserveEmbeddedSpread(string expression)
        {
            string input = $"class={expression}";
            using SourceReader source = new(new StringReader(input));

            AttributeToken token = AssertExpressionToken<AttributeToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                expression
            );

            Assert.That(token.HasFollowingItem, Is.False);
        }

        [TestCase("title=\"unterminated", 7)]
        [TestCase("class=)", 7)]
        [TestCase("class=value;next", 12)]
        [TestCase("class=(value\n)", 13)]
        [TestCase("class=", 7)]
        [TestCase("class!=", 8)]
        public static void TryTokenize_ShouldReportInvalidValue(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceDiagnostic error = AssertReportsError<AttributeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase(" \tclass=GetValue(, next=\"ok\")", 18)]
        [TestCase(" \tclass=(value + ), next=\"ok\")", 18)]
        [TestCase(" \tclass=[1, , 2], next=\"ok\")", 13)]
        public static void TryTokenize_ShouldRejectMalformedNestedValueWithoutGuessingAttributeBoundary(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            TokenizationResult result = AttributeToken.TryTokenize(state, out AttributeToken token);

            Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList()[0];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Error));
                    Assert.That(token, Is.Null);
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(error.Document, Is.SameAs(source.Document));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldReportInvalidBoundaryAtCurrentSourceLocationWithoutConsumingAttribute()
        {
            const string c_attribute = "  class=value; next=\"ok\")";
            using SourceReader source = new(new StringReader("p\n" + c_attribute));
            source.Consume(2);
            LexerState state = CreateStateFor(source);

            TokenizationResult result = AttributeToken.TryTokenize(state, out AttributeToken token);

            Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList()[0];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Error));
                    Assert.That(token, Is.Null);
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 14)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
                    Assert.That(source.Read(0, c_attribute.Length).ToString(), Is.EqualTo(c_attribute));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldRemoveQuotesFromAttributeName()
        {
            using SourceReader source = new(new StringReader("\"title\"=\"x\""));

            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            Assert.That(token.Name, Is.EqualTo("title"));
        }

        [Test]
        public static void TryTokenize_ShouldPreserveParenthesesInsideQuotedAttributeName()
        {
            using SourceReader source = new(new StringReader("\"(click)\"=\"play()\""));

            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            Assert.That(token.Name, Is.EqualTo("(click)"));
        }

        [TestCase("'(click)'", "(click)")]
        [TestCase("\"[value]\"", "[value]")]
        [TestCase("'name,!=value'", "name,!=value")]
        [TestCase("\"name with spaces\"", "name with spaces")]
        public static void TryTokenize_ShouldReadQuotedNameWithUnescapedValue(string quotedName, string name)
        {
            string input = $" \t{quotedName}!=value, next";
            using SourceReader source = new(new StringReader(input));

            AttributeToken token = AssertExpressionToken<AttributeToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 3),
                new SourceLocation(1, quotedName.Length + 10),
                "value"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Name, Is.EqualTo(name));
                    Assert.That(token.MustEscape, Is.False);
                    Assert.That(token.HasFollowingItem, Is.True);
                    Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" next"));
                }
            );
        }

        [TestCase("'checked'")]
        [TestCase("\"checked\"")]
        public static void TryTokenize_ShouldReadQuotedValuelessAttribute(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Name, Is.EqualTo("checked"));
                    Assert.That(token.Expression, Is.SameAs(CSharpSyntax.Empty));
                }
            );
        }

        [TestCase("'")]
        [TestCase("\"")]
        [TestCase("'title")]
        [TestCase("\"title")]
        [TestCase("''")]
        [TestCase("\"\"")]
        public static void TryTokenize_ShouldRejectUnclosedOrEmptyQuotedName(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<AttributeToken>(CreateStateFor(source));
        }

        [TestCase("'title'next")]
        [TestCase("\"title\"next")]
        public static void TryTokenize_ShouldRejectTextImmediatelyFollowingQuotedName(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<AttributeToken>(CreateStateFor(source));
        }

        [TestCase("'(click)'=\"play()\"")]
        [TestCase("\"(click)\"=\"play()\"")]
        [TestCase("'name,!=value'")]
        [TestCase("'name\"value'")]
        public static void WriteTo_ShouldPreserveQuotedName(string input)
        {
            using SourceReader source = new(new StringReader(input));
            using StringWriter output = new();
            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            token.WriteTo(new TokenWriter(output));

            Assert.That(output.ToString(), Is.EqualTo(input));
        }
    }
}
