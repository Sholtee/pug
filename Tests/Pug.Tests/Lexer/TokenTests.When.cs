/********************************************************************************
* TokenTests.When.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class WhenTokenTests : ExpressionTokenTest
    {
        [TestCase("when Role.Admin", "Role.Admin")]
        [TestCase("when   Role.Admin  ", "Role.Admin")]
        [TestCase("when\tRole.Admin", "Role.Admin")]
        [TestCase("when(Role.Admin)", "(Role.Admin)")]
        [TestCase("when \"admin\"", "\"admin\"")]
        public static void TryTokenize_ShouldReturnWhenToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<WhenToken>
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
            const string c_expression = "Model.Items[GetIndex(\"not ]\")].First(item => item.IsVisible)";
            string input = "when " + c_expression;
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<WhenToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                c_expression
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
        }

        [TestCase("Role.Admin", "")]
        [TestCase("Role.Admin", " \t")]
        [TestCase("condition ? Role.Admin : Role.User", "")]
        [TestCase("\"admin:root\"", "")]
        public static void TryTokenize_ShouldStopBeforeBlockExpansion(string expression, string trailingWhitespace)
        {
            const string c_expansion = ": p User";
            string statement = "when " + expression + trailingWhitespace;
            using SourceReader source = new(new StringReader(statement + c_expansion));

            AssertExpressionToken<WhenToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, statement.Length + 1),
                expression
            );
            Assert.That(source.Read(0, c_expansion.Length).ToString(), Is.EqualTo(c_expansion));
        }

        [TestCase("", "\n")]
        [TestCase("", "\r\n")]
        [TestCase(" \t", "\n")]
        [TestCase(" \t", "\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string trailingWhitespace, string lineBreak)
        {
            const string c_expression = "Role.Admin";
            string statement = "when " + c_expression + trailingWhitespace;
            using SourceReader source = new(new StringReader(statement + lineBreak + "p Administrator"));

            AssertExpressionToken<WhenToken>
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
        [TestCase("whenever Role.Admin")]
        [TestCase("WHEN Role.Admin")]
        [TestCase("whenRole.Admin")]
        [TestCase("when_Role.Admin")]
        [TestCase(" when Role.Admin")]
        [TestCase("-when Role.Admin")]
        [TestCase("case user.Role")]
        public static void TryTokenize_ShouldRejectNonWhenToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<WhenToken>(CreateStateFor(source));
        }

        [TestCase("when")]
        [TestCase("when ")]
        [TestCase("when\t")]
        [TestCase("when\n")]
        [TestCase("when Model.Items[0")]
        public static void TryTokenize_ShouldRetainTokenForInvalidExpression(string input)
        {
            using SourceReader source = new(new StringReader(input));

            SourceLocation tokenEnd = GetLineEndLocation(source, input);

            WhenToken token = AssertTokenizesWithError<WhenToken>(CreateStateFor(source), out SourceDiagnostic error);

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

        [Test]
        public static void TryTokenize_ShouldRetainTokenForTrailingContent()
        {
            const string c_input = "when Role.Admin garbage";
            using SourceReader source = new(new StringReader(c_input));

            WhenToken token = AssertTokenizesWithError<WhenToken>(CreateStateFor(source), out SourceDiagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 17)));
                    Assert.That(token.Expression.Syntax.ToFullString(), Is.EqualTo("Role.Admin"));
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, c_input.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                }
            );
        }
    }
}
