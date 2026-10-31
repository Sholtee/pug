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
    using Properties;

    [TestFixture]
    internal sealed class AttributeSpreadTokenTests : ExpressionTokenTest
    {
        [TestCase("{...attrs}", 1)]
        [TestCase("{!...attrs}", 1)]
        [TestCase(" \t{... \tattrs \t}", 3)]
        public static void TryTokenize_ShouldReadExpression(string input, int startColumn)
        {
            using SourceReader source = new(new StringReader(input + " next"));

            AssertExpressionToken<AttributeSpreadToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, startColumn),
                new SourceLocation(1, input.Length + 1),
                "attrs"
            );
        }

        // A closing brace bounds a missing expression, so tokenization returns a token with a diagnostic.
        [TestCase("{...}", 5)]
        [TestCase("{!...}", 6)]
        public static void TryTokenize_ShouldReturnTokenForClosedEmptySpreadWithMissingExpressionDiagnostic(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            AttributeSpreadToken token = AssertTokenizesWithError<AttributeSpreadToken>(CreateStateFor(source), out Diagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Expression.Syntax.IsMissing, Is.True);
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Code, Is.EqualTo("PUG005"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("{...attrs}", true)]
        [TestCase("{!...attrs}", false)]
        public static void TryTokenize_ShouldSetEscapingFromIndicator(string input, bool expectedMustEscape)
        {
            using SourceReader source = new(new StringReader(input));

            AttributeSpreadToken token = (AttributeSpreadToken) AssertTokenizes<AttributeSpreadToken>(CreateStateFor(source));

            Assert.That(token.MustEscape, Is.EqualTo(expectedMustEscape));
        }

        [TestCase("", false)]
        [TestCase(")", false)]
        [TestCase(" \t", false)]
        [TestCase(",", false)]
        [TestCase(", \t)", false)]
        [TestCase(" next", true)]
        [TestCase(",next", true)]
        [TestCase(" \t, next", true)]
        [TestCase("\r\nnext", true)]
        public static void TryTokenize_ShouldDetectFollowingItemFromTrailingContent(string suffix, bool expectedHasFollowingItem)
        {
            using SourceReader source = new(new StringReader("{...attrs}" + suffix));

            AttributeSpreadToken token = (AttributeSpreadToken) AssertTokenizes<AttributeSpreadToken>(CreateStateFor(source));

            Assert.That(token.HasFollowingItem, Is.EqualTo(expectedHasFollowingItem));
        }

        [TestCase("", 0)]
        [TestCase(")", 0)]
        [TestCase(" \t)", 2)]
        [TestCase(" next", 1)]
        [TestCase(",next", 1)]
        [TestCase(" \t, next", 3)]
        public static void TryTokenize_ShouldConsumeTrailingSeparator(string suffix, int consumedLength)
        {
            using SourceReader source = new(new StringReader("{...attrs}" + suffix));

            AssertTokenizes<AttributeSpreadToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 11 + consumedLength)));
                    Assert.That(source.Read(0, suffix.Length - consumedLength).ToString(), Is.EqualTo(suffix[consumedLength..]));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldPreserveNestedExpressionDelimiters()
        {
            const string c_value = "new Dictionary<object, object>() { [\"attr-2\"] = \"bar)\", ['x'] = '(' }";
            string input = $"{{...{c_value}}}";

            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<AttributeSpreadToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                c_value
            );
        }

        // A Pug backtick continues the C# expression onto the next line and becomes whitespace.
        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldReadBacktickContinuedMultilineExpression(string lineBreak)
        {
            string input = "{...GetAttributes(`" + lineBreak + "    attrs)}";
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<AttributeSpreadToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(2, 12),
                "GetAttributes( " + lineBreak + "    attrs)"
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldReportDiagnosticForUncontinuedExpressionLineBreak(string lineBreak)
        {
            string input = "{...GetAttributes(" + lineBreak + "    attrs)}";
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<AttributeSpreadToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(GetLineEndLocation(source, input)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("{...", "\n")]
        [TestCase("{...", "\r\n")]
        [TestCase("{...", "\r")]
        [TestCase("{!...", "\n")]
        [TestCase("{!...", "\r\n")]
        [TestCase("{!...", "\r")]
        public static void TryTokenize_ShouldReportDiagnosticForUncontinuedLineBreakBeforeExpression(string prefix, string lineBreak)
        {
            using SourceReader source = new(new StringReader(prefix + " \t" + lineBreak + "    attrs}"));

            Diagnostic error = AssertReportsError<AttributeSpreadToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, prefix.Length + 3)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        // A continuation before the expression permits a physical line break that would otherwise terminate the spread.
        [TestCase("{...", "\n")]
        [TestCase("{...", "\r\n")]
        [TestCase("{!...", "\n")]
        [TestCase("{!...", "\r\n")]
        public static void TryTokenize_ShouldReadMultilineExpressionWithLeadingBacktickContinuation(string prefix, string lineBreak)
        {
            using SourceReader source = new(new StringReader(prefix + " \t`" + lineBreak + "    attrs}"));

            AssertExpressionToken<AttributeSpreadToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(2, 11),
                lineBreak + "    attrs"
            );
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{!")]
        [TestCase("{attrs}")]
        [TestCase("{..attrs}")]
        [TestCase("{!..attrs}")]
        [TestCase("{!attrs}")]
        [TestCase("@attrs")]
        [TestCase("attrs")]
        [TestCase("text{...attrs}")]
        [TestCase(" \t{attrs}")]
        public static void TryTokenize_ShouldRejectNonSpreadInput(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<AttributeSpreadToken>(CreateStateFor(source));
        }

        [TestCase("{...attrs", 10)]
        [TestCase("{!...attrs", 11)]
        [TestCase("{...value;next}", 10)]
        [TestCase("{...attrs}x", 11)]
        public static void TryTokenize_ShouldReportInvalidExpressionWithoutConsumingSource(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<AttributeSpreadToken>(CreateStateFor(source));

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

        [TestCase("div({...first} {!...second})")]
        [TestCase("div({...first}, {!...second})")]
        [TestCase("p #[span({...first} {!...second})]")]
        public static void Lexer_ShouldTokenizeMultipleSpreads(string input)
        {
            using SourceReader source = new(new StringReader(input));

            string[]
                spreads = Tokenize(source)
                    .OfType<AttributeSpreadToken>()
                    .Select(static token => token.Expression.Syntax.ToFullString())
                    .ToArray(),
                expected = ["first", "second"];

            Assert.That(spreads, Is.EqualTo(expected));
        }

        [Test]
        public static void Lexer_ShouldPreserveMixedAttributeItemOrder()
        {
            using SourceReader source = new(new StringReader("div(first=one {...firstSpread} second=two, {!...secondSpread})"));

            string[]
                attributes = Tokenize(source)
                    .OfType<AttributeItemToken>()
                    .Select(static token => token.Expression.Syntax.ToFullString())
                    .ToArray(),
                expected = ["one", "firstSpread", "two", "secondSpread"];

            Assert.That(attributes, Is.EqualTo(expected));
        }

        [TestCase("button(@click=\"handleClick\")")]
        [TestCase("form(@submit.prevent)")]
        [TestCase("component(@[event]=\"handler\")")]
        [TestCase("template(#default)")]
        [TestCase("template(#[dynamicSlot])")]
        [TestCase("component(:[attribute]=value)")]
        public static void Lexer_ShouldNotTreatFrameworkAttributeSyntaxAsSpread(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Assert.That(Tokenize(source), Has.None.InstanceOf<AttributeSpreadToken>());
        }
    }
}
