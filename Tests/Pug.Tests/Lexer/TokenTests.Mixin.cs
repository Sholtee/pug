/********************************************************************************
* TokenTests.Mixin.cs                                                           *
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
    internal sealed class MixinTokenTests : TokenTest
    {
        [TestCase("mixin list", "list", null)]
        [TestCase("mixin  list", "list", null)]
        [TestCase("mixin\tlist", "list", null)]
        [TestCase("mixin list-item_1", "list-item_1", null)]
        [TestCase("mixin list()", "list", "")]
        [TestCase("mixin list(string[] items)", "list", "string[] items")]
        [TestCase("mixin list \t(string[] items)", "list", "string[] items")]
        [TestCase("mixin list(int count = 0)", "list", "int count = 0")]
        [TestCase("mixin list(Dictionary<string, object?> items)", "list", "Dictionary<string, object?> items")]
        [TestCase("mixin list(string label = \"not )\")", "list", "string label = \"not )\"")]
        public static void TryTokenize_ShouldProduceExpectedToken(string input, string name, string? parameters)
        {
            using SourceReader source = new(new StringReader(input));

            MixinToken token = (MixinToken) AssertTokenizes<MixinToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Name, Is.EqualTo(name));
                    Assert.That(token.InputList?.ToString(), Is.EqualTo(parameters is null ? null : $"({parameters})"));
                }
            );
        }

        [TestCase("mixin list")]
        [TestCase("mixin list()")]
        [TestCase("mixin list(string[] items)")]
        [TestCase("mixin list \t(string[] items)")]
        public static void TryTokenize_ShouldConsumeEntireDeclaration(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertTokenizes<MixinToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                }
            );
        }

        [TestCase("mixin list  ", "text")]
        [TestCase("mixin list\t", "\ntext")]
        [TestCase("mixin list(string[] items)  ", "text")]
        [TestCase("mixin list(string[] items)\t", "\r\ntext")]
        [TestCase("mixin list()", ": p")]
        public static void TryTokenize_ShouldLeaveFollowingContentUnread(string declaration, string remaining)
        {
            using SourceReader source = new(new StringReader(declaration + remaining));

            MixinToken token = (MixinToken) AssertTokenizes<MixinToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, declaration.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldPreserveSourceSpan()
        {
            SourceDocument document = new("template.pug");
            using SourceReader source = new(new StringReader("\n  mixin list()"), document);
            source.Consume(3);

            MixinToken token = (MixinToken) AssertTokenizes<MixinToken>(CreateStateFor(source));

            Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(document, new SourceLocation(2, 3), new SourceLocation(2, 15))));
        }

        [TestCase("mixin list")]
        [TestCase("mixin list()")]
        public static void TryTokenize_ShouldProduceNoDefaultsForParameterlessDeclaration(string input)
        {
            using SourceReader source = new(new StringReader(input));

            MixinToken token = (MixinToken) AssertTokenizes<MixinToken>(CreateStateFor(source));

            Assert.That(token.ParameterDefaults, Is.Empty);
        }

        [Test]
        public static void TryTokenize_ShouldAlignDefaultsWithParameters()
        {
            using SourceReader source = new(new StringReader("mixin list(string item, int count = 42, string label = \"x\")"));

            MixinToken token = (MixinToken) AssertTokenizes<MixinToken>(CreateStateFor(source));

            Assert.That
            (
                token.ParameterDefaults.Select(static value => value?.Syntax.ToString()),
                Is.EqualTo(new string?[] { null, "42", "\"x\"" })
            );
        }

        [Test]
        public static void TryTokenize_ShouldPreserveDefaultSourceSpans()
        {
            SourceDocument document = new("template.pug");
            using SourceReader source = new(new StringReader("\n  mixin list (string item, int count = 42, string label = \"x\")"), document);
            source.Consume(3);

            MixinToken token = (MixinToken) AssertTokenizes<MixinToken>(CreateStateFor(source));

            Assert.That
            (
                token.ParameterDefaults.Select(static value => value?.SourceSpan),
                Is.EqualTo
                (
                    new SourceSpan?[]
                    {
                        null,
                        new SourceSpan(document, new SourceLocation(2, 40), new SourceLocation(2, 42)),
                        new SourceSpan(document, new SourceLocation(2, 59), new SourceLocation(2, 62))
                    }
                )
            );
        }

        [TestCase("\n")]
        [TestCase("\r")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldReportInvalidExpressionForLineBreakInParameters(string lineBreak)
        {
            string input = $"mixin list(string[] items{lineBreak}string label)";
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<MixinToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Code, Is.EqualTo("PUG005"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 26)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("")]
        [TestCase("mixin")]
        [TestCase("mixin ")]
        [TestCase("mixin\t")]
        [TestCase("mixin\nlist")]
        [TestCase("mixinlist")]
        [TestCase("mixin-list")]
        [TestCase("mixin @list")]
        [TestCase("Mixin list")]
        [TestCase("list")]
        public static void TryTokenize_ShouldNotMatchNonMixinInput(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<MixinToken>(CreateStateFor(source));
        }

        [TestCase("mixin list(", 12)]
        [TestCase("mixin list(items)", 17)]
        [TestCase("mixin list (items)", 18)]
        [TestCase("mixin list(items, count)", 17)]
        public static void TryTokenize_ShouldReportInvalidExpressionForMalformedParameters(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<MixinToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("mixin list(__arglist)")]
        [TestCase("mixin list(string item, __arglist)")]
        [TestCase("mixin list([Obsolete] string item)")]
        [TestCase("mixin list(params string[] items)")]
        [TestCase("mixin list(ref string item)")]
        [TestCase("mixin list(out string item)")]
        [TestCase("mixin list(in string item)")]
        [TestCase("mixin list(this string item)")]
        [TestCase("mixin list(scoped string item)")]
        public static void TryTokenize_ShouldReportInvalidParametersForUnsupportedParameterSyntax(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<MixinToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.MixinToken_InvalidParameters));
                    Assert.That(error.Code, Is.EqualTo("PUG008"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 11)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("mixin list(string block)")]
        [TestCase("mixin list(string value, object block)")]
        [TestCase("mixin list(string @block)")]
        public static void TryTokenize_ShouldReportInvalidParametersForBlockParameter(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<MixinToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.MixinToken_InvalidParameters));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 11)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }
    }
}
