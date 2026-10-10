/********************************************************************************
* TokenTests.Unless.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class UnlessTokenTests : ExpressionTokenTest
    {
        [TestCase("unless user.IsAdmin", "user.IsAdmin")]
        [TestCase("unless   user.IsAdmin  ", "user.IsAdmin")]
        [TestCase("unless\tuser.IsAdmin", "user.IsAdmin")]
        [TestCase("unless(user.IsAdmin)", "(user.IsAdmin)")]
        [TestCase("unless await user.IsAdminAsync()", "await user.IsAdminAsync()")]
        public static void TryTokenize_ShouldReturnUnlessToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<UnlessToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                value
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_statement = "unless user.IsAdmin \t";
            using SourceReader source = new(new StringReader(c_statement + lineBreak + "p Restricted"));

            AssertExpressionToken<UnlessToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, c_statement.Length + 1),
                "user.IsAdmin"
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_statement.Length + 1)));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("user.IsAdmin", "")]
        [TestCase("user.IsAdmin", " \t")]
        [TestCase("user.IsAdmin ? true : false", "")]
        [TestCase("user.HasRole(\"admin:write\")", "")]
        public static void TryTokenize_ShouldStopBeforeBlockExpansion(string expression, string trailingWhitespace)
        {
            string statement = "unless " + expression + trailingWhitespace;
            using SourceReader source = new(new StringReader(statement + ": p Restricted"));

            AssertExpressionToken<UnlessToken>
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

        [TestCase("")]
        [TestCase("unlessuser.IsAdmin")]
        [TestCase("unless_user.IsAdmin")]
        [TestCase("UNLESS user.IsAdmin")]
        [TestCase("if user.IsAdmin")]
        [TestCase(" unless user.IsAdmin")]
        public static void TryTokenize_ShouldRejectNonUnlessToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<UnlessToken>(CreateStateFor(source));
        }

        [TestCase("unless")]
        [TestCase("unless ")]
        [TestCase("unless\t")]
        [TestCase("unless\n")]
        [TestCase("unless user.Items[0")]
        [TestCase("unless(user\r\n)")]
        public static void TryTokenize_ShouldRetainTokenForInvalidExpression(string input)
        {
            using SourceReader source = new(new StringReader(input));

            SourceLocation tokenEnd = GetLineEndLocation(source, input);

            UnlessToken token = AssertTokenizesWithError<UnlessToken>(CreateStateFor(source), out SourceDiagnostic error);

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

        [TestCase("unless user.IsAdmin extra", 21)]
        [TestCase("unless user.IsAdmin;", 20)]
        public static void TryTokenize_ShouldRetainTokenForUnexpectedText(string input, int column)
        {
            using SourceReader source = new(new StringReader(input));

            SourceLocation tokenEnd = GetLineEndLocation(source, input);

            UnlessToken token = AssertTokenizesWithError<UnlessToken>(CreateStateFor(source), out SourceDiagnostic error);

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
