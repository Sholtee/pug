/********************************************************************************
* TokenTests.KeywordExpressionToken.cs                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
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
    }
}
