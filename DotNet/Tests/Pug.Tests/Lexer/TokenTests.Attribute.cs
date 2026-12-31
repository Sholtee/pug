/********************************************************************************
* TokenTests.Attribute.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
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
        public static void TryTokenize_ShouldReadValuelessInput(string name)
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
        public static void TryTokenize_ShouldReadExpressionValue(string expression)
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
        }

        [TestCase("=", true)]
        [TestCase("!=", false)]
        public static void TryTokenize_ShouldDetermineEscapingFromAssignmentOperator(string assignment, bool mustEscape)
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
        public static void TryTokenize_ShouldConsumeSeparatorsOutsideSourceSpan(string input, string tokenText, string remaining)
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

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldLeaveFollowingAttributeAfterContinuedComment(string lineBreak)
        {
            using SourceReader source = new(new StringReader($"x=1`{lineBreak}  /*note*/ next=2)"));

            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Expression.SourceSpan!.Value.End, Is.EqualTo(new SourceLocation(1, 4)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(2, 11)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 12)));
                    Assert.That(source.Peek(0), Is.EqualTo('n'));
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
        public static void TryTokenize_ShouldDetectFollowingItemPresence(string input, bool expected)
        {
            using SourceReader source = new(new StringReader(input));

            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            Assert.That(token.HasFollowingItem, Is.EqualTo(expected));
        }

        [TestCase("attr=value, !{...attrs}", true)]
        [TestCase("attr!=value, !{...attrs}", true)]
        [TestCase("attr, !{...attrs}", false)]
        [TestCase("attr=value, {...attrs}", false)]
        [TestCase("attr=value, next", false)]
        [TestCase("attr=value)", false)]
        public static void TryTokenize_ShouldDetermineWhetherValueRequiresComma(string input, bool expected)
        {
            using SourceReader source = new(new StringReader(input));

            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            Assert.That(token.RequiresCommaAfterValue, Is.EqualTo(expected));
        }

        [TestCase(" ", "{...attrs}")]
        [TestCase(",", "!{...attrs}")]
        public static void TryTokenize_ShouldLeaveFollowingSpreadUnread(string separator, string remaining)
        {
            using SourceReader source = new(new StringReader($"attr=value{separator}{remaining}"));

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
        [TestCase("\"value !{...notSpread}\"")]
        [TestCase("value // {...notSpread}")]
        [TestCase("value // !{...notSpread}")]
        [TestCase("value /* {...notSpread} */")]
        [TestCase("value /* !{...notSpread} */")]
        public static void TryTokenize_ShouldKeepEmbeddedSpreadSyntaxInExpression(string expression)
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

        [TestCase("title=\"unterminated", 7, "CS1010")]
        [TestCase("class=)", 7, "CS1525")]
        [TestCase("class=value;next", 12, "PUG005")]
        [TestCase("class=(value\n)", 13, "CS1026")]
        [TestCase("class=", 7, "CS1733")]
        [TestCase("class!=", 8, "CS1733")]
        public static void TryTokenize_ShouldReportDiagnosticForInvalidValue(string input, int expectedColumn, string expectedCode)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<AttributeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Code, Is.EqualTo(expectedCode));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase(" \tclass=GetValue(, next=\"ok\")", 18, "CS0839")]
        [TestCase(" \tclass=(value + ), next=\"ok\")", 18, "CS1525")]
        [TestCase(" \tclass=[1, , 2], next=\"ok\")", 13, "CS1525")]
        public static void TryTokenize_ShouldReportPreciseNestedValueErrorLocation(string input, int expectedColumn, string expectedCode)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<AttributeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Code, Is.EqualTo(expectedCode));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        // Attribute tokenization is transactional: a malformed value leaves the reader at the attribute start.
        [TestCase(" \tclass=GetValue(, next=\"ok\")")]
        [TestCase(" \tclass=(value + ), next=\"ok\")")]
        [TestCase(" \tclass=[1, , 2], next=\"ok\")")]
        [TestCase("  class=value; next=\"ok\")")]
        public static void TryTokenize_ShouldReturnErrorWithoutConsumingInvalidValue(string attribute)
        {
            using SourceReader source = new(new StringReader("p\n" + attribute));
            source.Consume(2);

            TokenizationResult result = AttributeToken.TryTokenize(CreateStateFor(source), out AttributeToken token);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Error));
                    Assert.That(token, Is.Null);
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
                }
            );
        }

        // An invalid separator is reported relative to the reader's current line, not the document start.
        [Test]
        public static void TryTokenize_ShouldReportPreciseInvalidBoundaryLocationOnLaterLine()
        {
            using SourceReader source = new(new StringReader("p\n  class=value; next=\"ok\")"));
            source.Consume(2);

            Diagnostic error = AssertReportsError<AttributeToken>(CreateStateFor(source));

            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 14)));
        }

        [Test]
        public static void TryTokenize_ShouldExcludeQuotesFromNameBeforeEscapedValue()
        {
            using SourceReader source = new(new StringReader("\"title\"=\"x\""));

            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            Assert.That(token.Name, Is.EqualTo("title"));
        }

        [TestCase("'(click)'", "(click)")]
        [TestCase("\"[value]\"", "[value]")]
        [TestCase("'name,!=value'", "name,!=value")]
        [TestCase("\"name with spaces\"", "name with spaces")]
        public static void TryTokenize_ShouldReadQuotedNameBeforeUnescapedValue(string quotedName, string name)
        {
            string input = $" \t{quotedName}!=value";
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
                }
            );
        }

        [TestCase("'checked'", "checked")]
        [TestCase("\"checked\"", "checked")]
        [TestCase("'{...attributes}'", "{...attributes}")]
        [TestCase("\"{...attributes}\"", "{...attributes}")]
        [TestCase("'!{...attributes}'", "!{...attributes}")]
        [TestCase("\"!{...attributes}\"", "!{...attributes}")]
        public static void TryTokenize_ShouldReadQuotedValuelessName(string input, string name)
        {
            using SourceReader source = new(new StringReader(input));

            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Name, Is.EqualTo(name));
                    Assert.That(token.Expression, Is.SameAs(CSharpSyntax.Empty));
                }
            );
        }

        [TestCase("'")]
        [TestCase("\"")]
        [TestCase("'title")]
        [TestCase("\"title")]
        public static void TryTokenize_ShouldRejectUnclosedQuotedName(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<AttributeToken>(CreateStateFor(source));
        }

        [TestCase("''")]
        [TestCase("\"\"")]
        public static void TryTokenize_ShouldRejectEmptyQuotedName(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<AttributeToken>(CreateStateFor(source));
        }

        [TestCase("'title'next")]
        [TestCase("\"title\"next")]
        public static void TryTokenize_ShouldRejectTextFollowingQuotedName(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<AttributeToken>(CreateStateFor(source));
        }

        [TestCase(false, false, "attr=value\n")]
        [TestCase(true, false, "attr=value \n")]
        [TestCase(true, true, "attr=value, \n")]
        public static void WriteTo_ShouldWriteFollowingItemSeparator(bool hasFollowingItem, bool requiresComma, string expected)
        {
            AttributeToken token = new()
            {
                Name = "attr",
                SourceSpan = default,
                Expression = new
                (
                    SyntaxFactory.IdentifierName("value"),
                    null
                ),
                MustEscape = true,
                HasFollowingItem = hasFollowingItem,
                RequiresCommaAfterValue = requiresComma
            };

            Assert.That(TokenWriter.Stringify(token), Is.EqualTo(expected));
        }

        [TestCase("'(click)'=\"play()\"")]
        [TestCase("\"(click)\"=\"play()\"")]
        [TestCase("'name,!=value'")]
        [TestCase("'name\"value'")]
        public static void WriteTo_ShouldPreserveQuotedName(string input)
        {
            using SourceReader source = new(new StringReader(input));
            AttributeToken token = (AttributeToken) AssertTokenizes<AttributeToken>(CreateStateFor(source));

            Assert.That(TokenWriter.Stringify(token), Is.EqualTo(input + "\n"));
        }
    }
}
