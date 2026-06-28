/********************************************************************************
* TokenTests.CodeStatement.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class CodeStatementTokenTests
    {
        [TestCase("- var x = 10")]
        [TestCase("-   var x = 10")]
        [TestCase("-\tvar x = 10")]
        public static void TryTokenize_ShouldReturnCodeStatementToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            Assert.That(CodeStatementToken.TryTokenize(source, out Token? token), Is.True);
            Assert.That(
                token,
                Is.EqualTo(new CodeStatementToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, input.Length + 1),
                    Value = "var x = 10"
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string code = "var x = 10";
            string input = "- " + code + lineBreak + "p= x";
            SourceReader source = new(new StringReader(input));

            Assert.That(CodeStatementToken.TryTokenize(source, out Token? token), Is.True);
            Assert.That(
                token,
                Is.EqualTo(new CodeStatementToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, code.Length + 3),
                    Value = code
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, code.Length + 3)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("-")]
        [TestCase("- ")]
        [TestCase("-\n")]
        [TestCase("=")]
        [TestCase("!= html")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonCodeStatementToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            Assert.That(CodeStatementToken.TryTokenize(source, out Token? token), Is.False);
            Assert.That(token, Is.Null);
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
