/********************************************************************************
* TokenTests.While.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class WhileTokenTests : ExpressionTokenTest
    {
        [TestCase("while user.HasItems", "user.HasItems")]
        [TestCase("while   user.HasItems  ", "user.HasItems")]
        [TestCase("while\tuser.HasItems", "user.HasItems")]
        [TestCase("while(user.HasItems)", "(user.HasItems)")]
        public static void TryTokenize_ShouldReturnWhileToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<WhileToken>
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
            string input = "while " + c_expression;
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<WhileToken>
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
            const string c_expression = "user.HasItems";
            string statement = "while " + c_expression + trailingWhitespace;
            string input = statement + lineBreak + "p Item";
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<WhileToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, statement.Length + 1),
                c_expression
            );
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("user.HasItems", "")]
        [TestCase("user.HasItems", " \t")]
        [TestCase("user.HasItems ? user.IsReady : user.CanWait", "")]
        public static void TryTokenize_ShouldLeaveBlockExpansion(string expression, string trailingWhitespace)
        {
            string statement = "while " + expression + trailingWhitespace;
            const string c_expansion = ": p Item";
            using SourceReader source = new(new StringReader(statement + c_expansion));

            AssertExpressionToken<WhileToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, statement.Length + 1),
                expression
            );
            Assert.That(source.Read(0, c_expansion.Length).ToString(), Is.EqualTo(c_expansion));
        }

        [TestCase("")]
        [TestCase("whilst user.HasItems")]
        [TestCase("WHILE user.HasItems")]
        [TestCase("whileuser.HasItems")]
        [TestCase("while_user.HasItems")]
        [TestCase(" while user.HasItems")]
        [TestCase("-while user.HasItems")]
        [TestCase("if user.HasItems")]
        public static void TryTokenize_ShouldRejectNonWhileToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<WhileToken>(CreateStateFor(source));
        }

        [TestCase("while", 6)]
        [TestCase("while ", 7)]
        [TestCase("while\t", 7)]
        [TestCase("while\n", 6)]
        [TestCase("while\r\n", 6)]
        [TestCase("while user.Items[0", 19)]
        [TestCase("while user.HasItems junk", 21)]
        [TestCase("while user.HasItems\rnext", 20)]
        public static void TryTokenize_ShouldRetainTokenForInvalidExpression(string input, int column)
        {
            using SourceReader source = new(new StringReader(input));

            SourceLocation tokenEnd = GetLineEndLocation(source, input);

            WhileToken token = AssertTokenizesWithError<WhileToken>(CreateStateFor(source), out SourceDiagnostic error);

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
