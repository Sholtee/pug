/********************************************************************************
* TokenTests.ElseIf.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class ElseIfTokenTests : ExpressionTokenTest
    {
        [TestCase("else if user.IsAdmin", "user.IsAdmin")]
        [TestCase("else   if user.IsAdmin", "user.IsAdmin")]
        [TestCase("else\tif user.IsAdmin", "user.IsAdmin")]
        [TestCase("else if   user.IsAdmin  ", "user.IsAdmin")]
        [TestCase("else if\tuser.IsAdmin", "user.IsAdmin")]
        [TestCase("else if(user.IsAdmin)", "(user.IsAdmin)")]
        [TestCase("else if Model.Items[GetIndex(\"not ]\")].Any(item => item.IsVisible)", "Model.Items[GetIndex(\"not ]\")].Any(item => item.IsVisible)")]
        public static void TryTokenize_ShouldReturnElseIfToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<ElseIfToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                value
            );
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldLeaveLineEnding(string lineEnding)
        {
            const string c_input = "else if ready  ";
            using SourceReader source = new(new StringReader(c_input + lineEnding + "p next"));

            AssertExpressionToken<ElseIfToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, c_input.Length + 1),
                "ready"
            );
            Assert.That(source.Peek(0), Is.EqualTo(lineEnding[0]));
        }

        [TestCase("else if ready", "ready")]
        [TestCase("else if ready  ", "ready")]
        [TestCase("else if ready ? first : second", "ready ? first : second")]
        public static void TryTokenize_ShouldLeaveBlockExpansion(string input, string expression)
        {
            using SourceReader source = new(new StringReader(input + ": p next"));

            AssertExpressionToken<ElseIfToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                expression
            );
            Assert.That(source.Peek(0), Is.EqualTo(':'));
        }

        [TestCase("else")]
        [TestCase("elseif user.IsAdmin")]
        [TestCase("else iff user.IsAdmin")]
        [TestCase("else IF user.IsAdmin")]
        [TestCase("ELSE IF user.IsAdmin")]
        [TestCase(" if user.IsAdmin")]
        [TestCase("else\nif user.IsAdmin")]
        [TestCase("else \r\nif user.IsAdmin")]
        public static void TryTokenize_ShouldRejectNonElseIfToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<ElseIfToken>(CreateStateFor(source));
        }

        [TestCase("else if")]
        [TestCase("else if ")]
        [TestCase("else if\n")]
        [TestCase("else if user.Items[0")]
        [TestCase("else if ready\rnext")]
        public static void TryTokenize_ShouldRetainTokenForInvalidExpression(string input)
        {
            using SourceReader source = new(new StringReader(input));

            SourceLocation tokenEnd = GetLineEndLocation(source, input);

            ElseIfToken token = AssertTokenizesWithError<ElseIfToken>(CreateStateFor(source), out SourceDiagnostic error);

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
        public static void TryTokenize_ShouldRetainTokenForUnexpectedSuffix()
        {
            const string c_input = "else if true extra";
            using SourceReader source = new(new StringReader(c_input));

            ElseIfToken token = AssertTokenizesWithError<ElseIfToken>(CreateStateFor(source), out SourceDiagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 14)));
                    Assert.That(token.Expression.Syntax.ToFullString(), Is.EqualTo("true"));
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, c_input.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                }
            );
        }
    }
}
