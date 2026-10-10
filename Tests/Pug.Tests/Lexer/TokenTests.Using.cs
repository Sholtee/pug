/********************************************************************************
* TokenTests.Using.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class UsingTokenTests : TokenTest
    {
        [TestCase("using System", "System")]
        [TestCase("using  System.Collections.Generic  ", "System.Collections.Generic")]
        [TestCase("using\tSystem.Text", "System.Text")]
        [TestCase("using \tglobal::System.Text\t", "global::System.Text")]
        public static void TryTokenize_ShouldReturnUsingToken(string input, string namespaceName)
        {
            using SourceReader source = new(new StringReader(input));

            UsingToken token = (UsingToken) AssertTokenizes<UsingToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                    Assert.That(token.Value.ToFullString(), Is.EqualTo(namespaceName));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                }
            );
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_using = "using System.Text";
            using SourceReader source = new(new StringReader(c_using + lineBreak + "p Next"));

            UsingToken token = (UsingToken) AssertTokenizes<UsingToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, c_using.Length + 1)));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("")]
        [TestCase("use System")]
        [TestCase("USING System")]
        [TestCase("usingNamespace")]
        [TestCase(" using System")]
        [TestCase("-using System")]
        public static void TryTokenize_ShouldRejectNonUsingToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<UsingToken>(CreateStateFor(source));
        }

        [TestCase("using System;", 13)]
        [TestCase("using   System  ;", 17)]
        [TestCase("using static System.Math", 7)]
        [TestCase("using Alias = System.Text", 13)]
        [TestCase("using System..Text", 14)]
        public static void TryTokenize_ShouldRejectInvalidNamespace(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceDiagnostic error = AssertReportsError<UsingToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.UsingToken_InvalidNamespace));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("using System /* comment */ ;", 28)]
        [TestCase("using /* leading */ System /* first */ /* second */ ;", 53)]
        public static void TryTokenize_ShouldReportTrailingTokenAfterComments(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceDiagnostic error = AssertReportsError<UsingToken>(CreateStateFor(source));

            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
        }

        [Test]
        public static void TryTokenize_ShouldReportNamespaceErrorAtSourceLocation()
        {
            using SourceReader source = new(new StringReader("p\n  using System;"));
            source.Consume(4);

            SourceDiagnostic error = AssertReportsError<UsingToken>(CreateStateFor(source));

            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 15)));
        }

        [TestCase("using System;")]
        [TestCase("using ")]
        public static void TryTokenize_ShouldPreserveSourceOnError(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertReportsError<UsingToken>(CreateStateFor(source));

            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("using", 6)]
        [TestCase("using ", 7)]
        [TestCase("using  ", 8)]
        [TestCase("using \t", 8)]
        [TestCase("using\n", 6)]
        [TestCase("using\r\n", 6)]
        public static void TryTokenize_ShouldRejectEmptyValue(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceDiagnostic error = AssertReportsError<UsingToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(string.Format(Resources.Culture, Resources.KeywordValueToken_MissingValue, "using")));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [Test]
        public static void Tokenize_ShouldKeepImportsInPreamble()
        {
            const string c_input = """

                using System

                //- namespaces
                using System.Linq
                """;

            using SourceReader source = new(new StringReader(c_input));

            string[]
                namespaces = Tokenize(source)
                    .OfType<UsingToken>()
                    .Select(static token => token.Value.ToFullString())
                    .ToArray(),
                expected = ["System", "System.Linq"];

            Assert.That(namespaces, Is.EqualTo(expected));
        }

        [TestCase("doctype html")]
        [TestCase("p Body")]
        public static void Tokenize_ShouldTreatUsingAsTagAfterPreamble(string body)
        {
            using SourceReader source = new(new StringReader(body + "\nusing System"));

            string[] tags = Tokenize(source)
                .OfType<TagToken>()
                .Select(static token => token.Value)
                .ToArray();

            Assert.That(tags, Does.Contain("using"));
        }
    }
}
