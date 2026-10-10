/********************************************************************************
* TokenTests.If.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class IfTokenTests : ExpressionTokenTest
    {
        [TestCase("if user.IsAdmin", "user.IsAdmin")]
        [TestCase("if   user.IsAdmin  ", "user.IsAdmin")]
        [TestCase("if\tuser.IsAdmin", "user.IsAdmin")]
        [TestCase("if(user.IsAdmin)", "(user.IsAdmin)")]
        [TestCase("if controller.getIsAdmin()", "controller.getIsAdmin()")]
        [TestCase("if await controller.getIsAdmin()", "await controller.getIsAdmin()")]
        [TestCase("if /* leading */ user.IsAdmin /* trailing */  ", "/* leading */ user.IsAdmin /* trailing */")]
        public static void TryTokenize_ShouldReturnIfToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<IfToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                value
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
        }

        [Test]
        public static void TryTokenize_ShouldReadNestedExpression()
        {
            const string c_expression = "Model.Items[GetIndex(\"not ]\")].Any(item => item.IsVisible)";
            string input = "if " + c_expression;

            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<IfToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                c_expression
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
        }

        [TestCase("", "\n")]
        [TestCase("", "\r\n")]
        [TestCase(" \t", "\n")]
        [TestCase(" \t", "\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string trailingWhitespace, string lineBreak)
        {
            const string c_expression = "user.IsAdmin";
            string statement = "if " + c_expression + trailingWhitespace;
            string input = statement + lineBreak + "p Admin";
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<IfToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, statement.Length + 1),
                c_expression
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("user.IsAdmin", "")]
        [TestCase("user.IsAdmin", " \t")]
        [TestCase("user.IsAdmin ? true : false", "")]
        [TestCase("GetFlag(\"admin:write\")", "")]
        public static void TryTokenize_ShouldStopBeforeBlockExpansion(string expression, string trailingWhitespace)
        {
            string statement = "if " + expression + trailingWhitespace;
            using SourceReader source = new(new StringReader(statement + ": p Admin"));

            AssertExpressionToken<IfToken>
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

            string
                expression = c_firstExpressionLine + lineBreak + c_secondExpressionLine,
                input = "if " + expression + lineBreak + "p Welcome",
                expected = "user.IsEnabled " + lineBreak + c_secondExpressionLine;

            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<IfToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(2, c_secondExpressionLine.Length + 1),
                expected
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, c_secondExpressionLine.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("iff user.IsAdmin")]
        [TestCase("IF user.IsAdmin")]
        [TestCase("ifuser.IsAdmin")]
        [TestCase("if_user.IsAdmin")]
        [TestCase("unless user.IsAdmin")]
        [TestCase("unlessuser.IsAdmin")]
        [TestCase(" if user.IsAdmin")]
        [TestCase("\tif user.IsAdmin")]
        [TestCase("-if user.IsAdmin")]
        [TestCase("else if user.IsAdmin")]
        public static void TryTokenize_ShouldRejectNonIfToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<IfToken>(CreateStateFor(source));
        }

        [TestCase("if")]
        [TestCase("if ")]
        [TestCase("if\t")]
        [TestCase("if\n")]
        [TestCase("if user.Items[0")]
        [TestCase("if(user\n)")]
        public static void TryTokenize_ShouldRetainTokenForInvalidExpression(string input)
        {
            using SourceReader source = new(new StringReader(input));

            SourceLocation tokenEnd = GetLineEndLocation(source, input);

            IfToken token = AssertTokenizesWithError<IfToken>(CreateStateFor(source), out SourceDiagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(tokenEnd));
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(tokenEnd));
                    Assert.That(token.SourceSpan.Document, Is.SameAs(source.Document));
                    Assert.That(token.Expression.Syntax, Is.Not.Null);
                    Assert.That(source.Location, Is.EqualTo(tokenEnd));
                }
            );
        }

        [TestCase("if user.IsAdmin extra", 17)]
        [TestCase("if user.IsAdmin;", 16)]
        public static void TryTokenize_ShouldRetainTokenForUnexpectedText(string input, int column)
        {
            using SourceReader source = new(new StringReader(input));

            SourceLocation tokenEnd = GetLineEndLocation(source, input);

            IfToken token = AssertTokenizesWithError<IfToken>(CreateStateFor(source), out SourceDiagnostic error);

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
