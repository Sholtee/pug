/********************************************************************************
* TokenTests.Case.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class CaseTokenTests : ExpressionTokenTest
    {
        [TestCase("case user.Role", "user.Role")]
        [TestCase("case   user.Role  ", "user.Role")]
        [TestCase("case\tuser.Role", "user.Role")]
        [TestCase("case(user.Role)", "(user.Role)")]
        [TestCase("case user.IsAdmin ? Role.Admin : Role.User", "user.IsAdmin ? Role.Admin : Role.User")]
        [TestCase("case Model.Items[GetIndex(\"not ]\")].First(item => item.IsVisible)", "Model.Items[GetIndex(\"not ]\")].First(item => item.IsVisible)")]
        public static void TryTokenize_ShouldReturnCaseToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<CaseToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                value
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
        }

        [Test]
        public static void TryTokenize_ShouldUseCurrentLocation()
        {
            const string
                c_prefix = "p\n  ",
                c_input = "case user.Role";
            using SourceReader source = new(new StringReader(c_prefix + c_input));
            source.Consume(c_prefix.Length);

            CaseToken token = AssertExpressionToken<CaseToken>
            (
                CreateStateFor(source),
                new SourceLocation(2, 3),
                new SourceLocation(2, c_input.Length + 3),
                "user.Role"
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.Document, Is.SameAs(source.Document));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldReadContinuedExpression(string lineBreak)
        {
            const string c_lastLine = "    Role.User";
            string input = "case user.Role ??`" + lineBreak + c_lastLine;
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<CaseToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(2, c_lastLine.Length + 1),
                "user.Role ?? " + lineBreak + c_lastLine
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, c_lastLine.Length + 1)));
        }

        [TestCase("", "\n")]
        [TestCase("", "\r\n")]
        [TestCase(" \t", "\n")]
        [TestCase(" \t", "\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string trailingWhitespace, string lineBreak)
        {
            const string c_expression = "user.Role";

            string
                statement = "case " + c_expression + trailingWhitespace,
                input = statement + lineBreak + "when Role.Admin";

            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<CaseToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, statement.Length + 1),
                c_expression
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("")]
        [TestCase("cases user.Role")]
        [TestCase("CASE user.Role")]
        [TestCase("caseuser.Role")]
        [TestCase("case_user.Role")]
        [TestCase(" case user.Role")]
        [TestCase("-case user.Role")]
        [TestCase("when Role.Admin")]
        public static void TryTokenize_ShouldRejectNonCaseToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<CaseToken>(CreateStateFor(source));
        }

        [TestCase("case", 5)]
        [TestCase("case ", 6)]
        [TestCase("case\t", 6)]
        [TestCase("case\n", 5)]
        [TestCase("case\r\n", 5)]
        [TestCase("case user.Items[0", 18)]
        [TestCase("case user.Role extra", 16)]
        [TestCase("case user.Role: p Admin", 15)]
        public static void TryTokenize_ShouldRetainTokenForInvalidExpression(string input, int column)
        {
            using SourceReader source = new(new StringReader(input));

            SourceLocation tokenEnd = GetLineEndLocation(source, input);

            CaseToken token = AssertTokenizesWithError<CaseToken>(CreateStateFor(source), out SourceDiagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, column)));
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(tokenEnd));
                    Assert.That(token.SourceSpan.Document, Is.SameAs(source.Document));
                    Assert.That(token.Expression.Syntax, Is.Not.Null);
                    Assert.That(source.Location, Is.EqualTo(tokenEnd));
                }
            );
        }
    }
}
