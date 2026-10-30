/********************************************************************************
* TokenTests.KeywordExpressionToken.cs                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture(typeof(IfToken), "if")]
    [TestFixture(typeof(UnlessToken), "unless")]
    [TestFixture(typeof(ElseIfToken), "else if")]
    [TestFixture(typeof(WhileToken), "while")]
    [TestFixture(typeof(CaseToken), "case")]
    [TestFixture(typeof(WhenToken), "when")]
    internal sealed class KeywordExpressionTokenTests<TToken>(string keyword) : TokenTest where TToken : KeywordExpressionToken
    {
        [TestCase("_value")]
        [TestCase(".value")]
        [TestCase("-value")]
        [TestCase("\u00a0true")]
        [TestCase("\uffff")]
        public void TryTokenize_ShouldRejectKeywordWithoutRecognizedBoundary(string suffix)
        {
            using SourceReader source = new(new StringReader(keyword + suffix));

            AssertRejects<TToken>(CreateStateFor(source));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TryTokenize_ShouldRejectLongNonKeywordWithoutChangingState(bool startsWithKeyword)
        {
            string input = (startsWithKeyword ? keyword : "x") + new string('x', 8192);
            using SourceReader source = new(new StringReader(input));

            AssertRejects<TToken>(CreateStateFor(source));
        }

        [TestCase("")]
        [TestCase(" ")]
        [TestCase("\t")]
        public void TryTokenize_ShouldRetainMissingExpression(string whitespace)
        {
            using SourceReader source = new(new StringReader(keyword + whitespace + "\np next"));

            TToken token = AssertTokenizesWithError<TToken>(CreateStateFor(source), out _);

            Assert.That(token.Expression.Syntax.IsMissing, Is.True);
        }

        [TestCase(" value + : p ignored", "\n")]
        [TestCase(" value + : p ignored", "\r\n")]
        [TestCase(" value extra: p ignored", "\n")]
        [TestCase(" value extra: p ignored", "\r\n")]
        [TestCase("", "\n")]
        [TestCase(" \t", "\n")]
        public void TryTokenize_ShouldConsumeMalformedHeader(string suffix, string lineBreak)
        {
            string statement = keyword + suffix;
            using SourceReader source = new(new StringReader(statement + lineBreak + "p next"));

            TToken token = AssertTokenizesWithError<TToken>(CreateStateFor(source), out _);

            Assert.Multiple
            (
                () =>
                {
                    // A colon inside a malformed header cannot start a separate block expansion.
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [Test]
        public void TryTokenize_ShouldRetainMalformedExpression()
        {
            using SourceReader source = new(new StringReader(keyword + " value +"));

            TToken token = AssertTokenizesWithError<TToken>(CreateStateFor(source), out _);

            Assert.That(token.Expression.Syntax, Is.TypeOf<BinaryExpressionSyntax>());
            BinaryExpressionSyntax expression = (BinaryExpressionSyntax) token.Expression.Syntax;
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression.Left.ToString(), Is.EqualTo("value"));
                    // The missing right operand remains available in the recovered syntax.
                    Assert.That(expression.Right.IsMissing, Is.True);
                }
            );
        }

        [TestCase(" value + : p ignored", 10)]
        [TestCase(" value extra: p ignored", 8)]
        [TestCase("", 1)]
        [TestCase(" \t", 3)]
        public void TryTokenize_ShouldLocateHeaderError(string suffix, int errorOffset)
        {
            using SourceReader source = new(new StringReader(keyword + suffix + "\np next"));

            AssertTokenizesWithError<TToken>(CreateStateFor(source), out Diagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Code, Is.EqualTo("PUG005"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, keyword.Length + errorOffset)));
                }
            );
        }

        [Test]
        public void TryTokenize_ShouldOffsetRecoveredSourceSpan()
        {
            const string c_prefix = "p\n  ";
            string statement = keyword + " value +";
            using SourceReader source = new(new StringReader(c_prefix + statement));
            source.Consume(c_prefix.Length);

            TToken token = AssertTokenizesWithError<TToken>(CreateStateFor(source), out _);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.Document, Is.SameAs(source.Document));
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(2, statement.Length + 3)));
                }
            );
        }

        [Test]
        public void TryTokenize_ShouldOffsetRecoveredDiagnostic()
        {
            const string c_prefix = "p\n  ";
            string statement = keyword + " value +";
            using SourceReader source = new(new StringReader(c_prefix + statement));
            source.Consume(c_prefix.Length);

            AssertTokenizesWithError<TToken>(CreateStateFor(source), out Diagnostic error);

            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, statement.Length + 3)));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public void TryTokenize_ShouldConsumeMalformedContinuation(string lineBreak)
        {
            const string c_lastLine = "    )";
            string statement = keyword + " value +`" + lineBreak + c_lastLine;
            using SourceReader source = new(new StringReader(statement + lineBreak + "p next"));

            TToken token = AssertTokenizesWithError<TToken>(CreateStateFor(source), out _);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(2, c_lastLine.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public void TryTokenize_ShouldLocateContinuedError(string lineBreak)
        {
            using SourceReader source = new(new StringReader(keyword + " value +`" + lineBreak + "    )"));

            AssertTokenizesWithError<TToken>(CreateStateFor(source), out Diagnostic error);

            // Case reads a full line and points at the unexpected ')'; block headers report the missing operand.
            SourceLocation expectedLocation = typeof(TToken) == typeof(CaseToken)
                ? new(2, 5)
                : new(1, keyword.Length + 9);
            Assert.That(error.Location, Is.EqualTo(expectedLocation));
        }
    }
}
