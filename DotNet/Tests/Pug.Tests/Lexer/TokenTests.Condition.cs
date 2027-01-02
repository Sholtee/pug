/********************************************************************************
* TokenTests.Condition.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class ConditionTokenTests : ExpressionTokenTest
    {
        [TestCase("if user.IsAdmin", "user.IsAdmin", false)]
        [TestCase("if   user.IsAdmin  ", "user.IsAdmin", false)]
        [TestCase("if\tuser.IsAdmin", "user.IsAdmin", false)]
        [TestCase("if(user.IsAdmin)", "(user.IsAdmin)", false)]
        [TestCase("if controller.getIsAdmin()", "controller.getIsAdmin()", false)]
        [TestCase("if await controller.getIsAdmin()", "await controller.getIsAdmin()", false)]
        [TestCase("if /* leading */ user.IsAdmin /* trailing */  ", "/* leading */ user.IsAdmin /* trailing */", false)]
        [TestCase("unless user.IsAdmin", "user.IsAdmin", true)]
        [TestCase("unless   user.IsAdmin  ", "user.IsAdmin", true)]
        [TestCase("unless\tuser.IsAdmin", "user.IsAdmin", true)]
        [TestCase("unless(user.IsAdmin)", "(user.IsAdmin)", true)]
        [TestCase("unless await user.IsAdminAsync()", "await user.IsAdminAsync()", true)]
        public static void TryTokenize_ShouldReadCondition(string input, string value, bool isNegated)
        {
            using SourceReader source = new(new StringReader(input));

            ConditionToken token = AssertExpressionToken<ConditionToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                value
            );
            Assert.That(token.IsNegated, Is.EqualTo(isNegated));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
        }

        [Test]
        public static void TryTokenize_ShouldReadNestedExpression()
        {
            const string c_expression = "Model.Items[GetIndex(\"not ]\")].Any(item => item.IsVisible)";
            string input = "if " + c_expression;

            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<ConditionToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                c_expression
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
        }

        [TestCase("if", "", "\n")]
        [TestCase("if", "", "\r\n")]
        [TestCase("if", " \t", "\n")]
        [TestCase("if", " \t", "\r\n")]
        [TestCase("unless", " \t", "\n")]
        [TestCase("unless", " \t", "\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string keyword, string trailingWhitespace, string lineBreak)
        {
            const string c_expression = "user.IsAdmin";
            string statement = keyword + " " + c_expression + trailingWhitespace;
            using SourceReader source = new(new StringReader(statement + lineBreak + "p Admin"));

            AssertExpressionToken<ConditionToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, statement.Length + 1),
                c_expression
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("if", "user.IsAdmin", "")]
        [TestCase("if", "user.IsAdmin", " \t")]
        [TestCase("if", "user.IsAdmin ? true : false", "")]
        [TestCase("if", "GetFlag(\"admin:write\")", "")]
        [TestCase("unless", "user.IsAdmin", "")]
        [TestCase("unless", "user.IsAdmin", " \t")]
        [TestCase("unless", "user.IsAdmin ? true : false", "")]
        [TestCase("unless", "user.HasRole(\"admin:write\")", "")]
        public static void TryTokenize_ShouldStopBeforeBlockExpansion(string keyword, string expression, string trailingWhitespace)
        {
            string statement = keyword + " " + expression + trailingWhitespace;
            using SourceReader source = new(new StringReader(statement + ": p Admin"));

            AssertExpressionToken<ConditionToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, statement.Length + 1),
                expression
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
                    Assert.That(source.Peek(0), Is.EqualTo(':'));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldPreserveContinuedIndentation(string lineBreak)
        {
            const string
                c_firstExpressionLine = "user.IsEnabled`",
                c_secondExpressionLine = "    && user.CanLogin";

            using SourceReader source = new
            (
                new StringReader("if " + c_firstExpressionLine + lineBreak + c_secondExpressionLine + lineBreak + "p Welcome")
            );

            AssertExpressionToken<ConditionToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(2, c_secondExpressionLine.Length + 1),
                "user.IsEnabled " + lineBreak + c_secondExpressionLine
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, c_secondExpressionLine.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("iff user.IsAdmin")]
        [TestCase("IF user.IsAdmin")]
        [TestCase("ifuser.IsAdmin")]
        [TestCase("if_user.IsAdmin")]
        [TestCase("unlessuser.IsAdmin")]
        [TestCase("unless_user.IsAdmin")]
        [TestCase("UNLESS user.IsAdmin")]
        [TestCase(" unless user.IsAdmin")]
        [TestCase(" if user.IsAdmin")]
        [TestCase("\tif user.IsAdmin")]
        [TestCase("-if user.IsAdmin")]
        [TestCase("else if user.IsAdmin")]
        public static void TryTokenize_ShouldRejectNonConditionToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<ConditionToken>(CreateStateFor(source));
        }

        [TestCase("if", "CS1733")]
        [TestCase("if ", "CS1733")]
        [TestCase("if\t", "CS1733")]
        [TestCase("if\n", "CS1733")]
        [TestCase("if user.Items[0", "CS1003")]
        [TestCase("if(user\n)", "CS1026")]
        [TestCase("unless", "CS1733")]
        [TestCase("unless ", "CS1733")]
        [TestCase("unless\t", "CS1733")]
        [TestCase("unless\n", "CS1733")]
        [TestCase("unless user.Items[0", "CS1003")]
        [TestCase("unless(user\r\n)", "CS1026")]
        public static void TryTokenize_ShouldRetainInvalidExpression(string input, string expectedCode)
        {
            using SourceReader source = new(new StringReader(input));

            SourceLocation tokenEnd = GetLineEndLocation(source, input);

            ConditionToken token = AssertTokenizesWithError<ConditionToken>(CreateStateFor(source), out Diagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Code, Is.EqualTo(expectedCode));
                    Assert.That(error.Location, Is.EqualTo(tokenEnd));
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(source.Document, new SourceLocation(1, 1), tokenEnd)));
                    // A malformed expression still consumes its complete logical line.
                    Assert.That(source.Location, Is.EqualTo(tokenEnd));
                }
            );
        }

        [TestCase("if user.IsAdmin extra", 17)]
        [TestCase("if user.IsAdmin;", 16)]
        [TestCase("unless user.IsAdmin extra", 21)]
        [TestCase("unless user.IsAdmin;", 20)]
        public static void TryTokenize_ShouldKeepTokenWithUnexpectedText(string input, int column)
        {
            using SourceReader source = new(new StringReader(input));

            SourceLocation tokenEnd = GetLineEndLocation(source, input);

            ConditionToken token = AssertTokenizesWithError<ConditionToken>(CreateStateFor(source), out Diagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, column)));
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(source.Document, new SourceLocation(1, 1), tokenEnd)));
                    // A malformed expression still consumes its complete logical line.
                    Assert.That(source.Location, Is.EqualTo(tokenEnd));
                }
            );
        }
    }
}
