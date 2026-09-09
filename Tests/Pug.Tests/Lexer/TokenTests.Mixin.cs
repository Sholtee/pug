/********************************************************************************
* TokenTests.Mixin.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;
    using Properties;

    [TestFixture]
    internal sealed class MixinTokenTests : TokenTest
    {
        #region Private
        private static MixinToken AssertMixinToken(LexerState state, SourceLocation end, string name, string? parameters)
        {
            Token token = AssertTokenizes<MixinToken>(state);

            Assert.That(token, Is.TypeOf<MixinToken>());

            MixinToken mixinToken = (MixinToken) token;
            ParameterListSyntax? parameterList = mixinToken.InputList;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(mixinToken.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(mixinToken.SourceSpan.End, Is.EqualTo(end));
                    Assert.That(mixinToken.Name, Is.EqualTo(name));
                    Assert.That(parameterList?.ToString(), Is.EqualTo(parameters is null ? null : $"({parameters})"));
                }
            );

            return mixinToken;
        }
        #endregion

        [TestCase("mixin list", "list", null)]
        [TestCase("mixin  list", "list", null)]
        [TestCase("mixin\tlist", "list", null)]
        [TestCase("mixin  list-item_1", "list-item_1", null)]
        [TestCase("mixin list()", "list", "")]
        [TestCase("mixin list(string[] items)", "list", "string[] items")]
        [TestCase("mixin list (string[] items)", "list", "string[] items")]
        [TestCase("mixin defaultParam(int i = 0)", "defaultParam", "int i = 0")]
        public static void TryTokenize_ShouldReturnMixinToken(string input, string name, string? parameters)
        {
            using SourceReader source = new(new StringReader(input));

            AssertMixinToken(new LexerState(source), new SourceLocation(1, input.Length + 1), name, parameters);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldConsumeTrailingSpacesAfterName()
        {
            const string c_input = "mixin list  text";
            int tokenEnd = c_input.IndexOf("text", StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(c_input));

            AssertMixinToken(new LexerState(source), new SourceLocation(1, tokenEnd + 1), "list", null);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [Test]
        public static void TryTokenize_ShouldConsumeTrailingSpacesAfterParameters()
        {
            const string c_input = "mixin list(string[] items)  text";
            int tokenEnd = c_input.IndexOf("text", StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(c_input));

            AssertMixinToken(new LexerState(source), new SourceLocation(1, tokenEnd + 1), "list", "string[] items");
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [Test]
        public static void TryTokenize_ShouldHandleNestedParameters()
        {
            const string c_parameters = "Dictionary<string, object?> items, string label = \"not )\"";
            string input = $"mixin list({c_parameters})";

            using SourceReader source = new(new StringReader(input));

            AssertMixinToken(new LexerState(source), new SourceLocation(1, input.Length + 1), "list", c_parameters);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldRejectLineBreaksInParameters_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldRejectLineBreaksInParameters_WithCrLf")]
        public static void TryTokenize_ShouldRejectLineBreaksInParameters(string lineBreak)
        {
            string parameters = "string[] items" + lineBreak + "string label";
            string input = $"mixin list({parameters})";

            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<MixinToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(GetLineEndLocation(source, input)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("")]
        [TestCase("mixin")]
        [TestCase("mixin ")]
        [TestCase("mixin\t")]
        [TestCase("mixin\nlist")]
        [TestCase("mixinlist")]
        [TestCase("mixin-list")]
        [TestCase("mixin @list")]
        [TestCase("list")]
        public static void TryTokenize_ShouldRejectNonMixinToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<MixinToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("mixin list(", 12)]
        [TestCase("mixin list(items)", 17)]
        [TestCase("mixin list (items)", 18)]
        [TestCase("mixin list(items, count)", 17)]
        public static void TryTokenize_ShouldThrowForInvalidParameters(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<MixinToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("mixin list([Obsolete] string item)")]
        [TestCase("mixin list(params string[] items)")]
        [TestCase("mixin list(ref string item)")]
        [TestCase("mixin list(out string item)")]
        [TestCase("mixin list(in string item)")]
        [TestCase("mixin list(this string item)")]
        [TestCase("mixin list(scoped string item)")]
        public static void TryTokenize_ShouldThrowForUnsupportedParameters(string input)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<MixinToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.MixinToken_InvalidParameters));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 11)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("mixin list(string block)")]
        [TestCase("mixin list(string value, object block)")]
        [TestCase("mixin list(string @block)")]
        public static void TryTokenize_ShouldThrowForReservedBlockParameter(string input)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<MixinToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.MixinToken_InvalidParameters));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 11)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
