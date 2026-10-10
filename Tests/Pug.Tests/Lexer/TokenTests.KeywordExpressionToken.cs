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
        public void TryTokenize_ShouldRetainMissingExpressionAtLineBoundary(string whitespace)
        {
            string statement = keyword + whitespace;
            using SourceReader source = new(new StringReader(statement + "\np next"));

            TToken token = AssertTokenizesWithError<TToken>(CreateStateFor(source), out SourceDiagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
                    Assert.That(token.Expression.Syntax.IsMissing, Is.True);
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                    Assert.That(source.Read(0, 7).ToString(), Is.EqualTo("\np next"));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public void TryTokenize_ShouldConsumeMalformedExpressionThroughColonRemainder(string lineBreak)
        {
            string statement = keyword + " value + : p ignored";
            using SourceReader source = new(new StringReader(statement + lineBreak + "p next"));

            TToken token = AssertTokenizesWithError<TToken>(CreateStateFor(source), out SourceDiagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, keyword.Length + 10)));
                    Assert.That(token.Expression.Syntax, Is.TypeOf<BinaryExpressionSyntax>());
                    Assert.That(((BinaryExpressionSyntax) token.Expression.Syntax).Left.ToString(), Is.EqualTo("value"));
                    Assert.That(((BinaryExpressionSyntax) token.Expression.Syntax).Right.IsMissing, Is.True);
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public void TryTokenize_ShouldConsumeUnexpectedSuffixThroughLogicalLineEnd(string lineBreak)
        {
            string statement = keyword + " value extra: p ignored";
            using SourceReader source = new(new StringReader(statement + lineBreak + "p next"));

            TToken token = AssertTokenizesWithError<TToken>(CreateStateFor(source), out SourceDiagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, keyword.Length + 8)));
                    Assert.That(token.Expression.Syntax, Is.Not.Null);
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [Test]
        public void TryTokenize_ShouldRetainMalformedExpressionAtCurrentSourceLocation()
        {
            const string c_prefix = "p\n  ";
            string statement = keyword + " value +";
            using SourceReader source = new(new StringReader(c_prefix + statement + "\np next"));
            source.Consume(c_prefix.Length);

            TToken token = AssertTokenizesWithError<TToken>(CreateStateFor(source), out SourceDiagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, statement.Length + 3)));
                    Assert.That(token.Expression.Syntax, Is.TypeOf<BinaryExpressionSyntax>());
                    Assert.That(((BinaryExpressionSyntax) token.Expression.Syntax).Left.ToString(), Is.EqualTo("value"));
                    Assert.That(((BinaryExpressionSyntax) token.Expression.Syntax).Right.IsMissing, Is.True);
                    Assert.That(token.SourceSpan.Document, Is.SameAs(source.Document));
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(2, statement.Length + 3)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                    Assert.That(source.Peek(0), Is.EqualTo('\n'));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public void TryTokenize_ShouldRetainMalformedContinuationThroughLastLogicalLine(string lineBreak)
        {
            const string c_lastLine = "    )";
            string statement = keyword + " value +`" + lineBreak + c_lastLine;
            using SourceReader source = new(new StringReader(statement + lineBreak + "p next"));
            SourceLocation expectedErrorLocation = typeof(TToken) == typeof(CaseToken)
                ? new(2, 5)
                : new(1, keyword.Length + 9);

            TToken token = AssertTokenizesWithError<TToken>(CreateStateFor(source), out SourceDiagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(expectedErrorLocation));
                    Assert.That(token.Expression.Syntax, Is.TypeOf<BinaryExpressionSyntax>());
                    Assert.That(((BinaryExpressionSyntax) token.Expression.Syntax).Left.ToString(), Is.EqualTo("value"));
                    Assert.That(((BinaryExpressionSyntax) token.Expression.Syntax).Right.IsMissing, Is.True);
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(2, c_lastLine.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }
    }
}
