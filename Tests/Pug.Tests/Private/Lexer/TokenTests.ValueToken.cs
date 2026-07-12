/********************************************************************************
* TokenTests.ValueToken.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class ValueTokenTests
    {
        private static readonly char[] s_attributeTerminators = [' ', '\t', '\r', '\n', ')', ','];

        [Test]
        public static void ReadString_ShouldReadUntilUnescapedQuote()
        {
            const string input = "\"She said \\\"hi\\\"\" next";
            SourceReader source = new(new StringReader(input));

            ReadOnlySpan<char> value = ValueToken.ReadString(source, 0, out int tokenEnd);

            Assert.That(value.ToString(), Is.EqualTo("\"She said \\\"hi\\\"\""));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" next", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadString_ShouldCloseQuoteAfterEscapedBackslash()
        {
            const string input = "\"path\\\\\" tail";
            SourceReader source = new(new StringReader(input));

            ReadOnlySpan<char> value = ValueToken.ReadString(source, 0, out int tokenEnd);

            Assert.That(value.ToString(), Is.EqualTo("\"path\\\\\""));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadString_ShouldReadSingleQuotedString()
        {
            const string input = "'She said \"it\\'s fine\"' next";
            SourceReader source = new(new StringReader(input));

            ReadOnlySpan<char> value = ValueToken.ReadString(source, 0, out int tokenEnd);

            Assert.That(value.ToString(), Is.EqualTo("'She said \"it\\'s fine\"'"));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" next", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadString_ShouldThrowForUnclosedString()
        {
            const string input = "\"unterminated \\\"";
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => ValueToken.ReadString(source, 0, out _)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidString));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadString_ShouldThrowForMissingOpeningQuote()
        {
            const string input = "name name";
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => ValueToken.ReadString(source, 0, out _)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidString));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadEnclosedExpression_ShouldReadNestedDelimiters()
        {
            const string input = "(Call(items[GetIndex(\"not ]\")], new[] { \"not }\" }, \"not )\")) tail";
            SourceReader source = new(new StringReader(input));

            ReadOnlySpan<char> value = ValueToken.ReadEnclosedExpression(source, 0, out int tokenEnd);

            Assert.That(value.ToString(), Is.EqualTo("Call(items[GetIndex(\"not ]\")], new[] { \"not }\" }, \"not )\")"));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Read(0, tokenEnd).ToString(), Is.EqualTo(input.Substring(0, tokenEnd)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadEnclosedExpression_ShouldThrowForUnclosedExpression()
        {
            const string input = "(Call(items[0])";
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => ValueToken.ReadEnclosedExpression(source, 0, out _)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadEnclosedExpression_ShouldThrowForMissingOpeningDelimiter()
        {
            SourceReader source = new(new StringReader("name"));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => ValueToken.ReadEnclosedExpression(source, 0, out _)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadEnclosedExpression_ShouldReadBraceExpression()
        {
            const string input = "{new { Text = \"not }\" }} tail";
            SourceReader source = new(new StringReader(input));

            ReadOnlySpan<char> value = ValueToken.ReadEnclosedExpression(source, 0, out int tokenEnd);

            Assert.That(value.ToString(), Is.EqualTo("new { Text = \"not }\" }"));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldReadUntilTerminator()
        {
            const string input = "isSelected, checked";
            SourceReader source = new(new StringReader(input));

            ReadOnlySpan<char> value = ValueToken.ReadExpression(source, 0, s_attributeTerminators, out int tokenEnd);

            Assert.That(value.ToString(), Is.EqualTo("isSelected"));
            Assert.That(tokenEnd, Is.EqualTo("isSelected".Length));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldSkipNestedExpressions()
        {
            const string expression = "items[GetIndex(\" \")].ToString()";
            SourceReader source = new(new StringReader(expression + " next"));

            ReadOnlySpan<char> value = ValueToken.ReadExpression(source, 0, s_attributeTerminators, out int tokenEnd);

            Assert.That(value.ToString(), Is.EqualTo(expression));
            Assert.That(tokenEnd, Is.EqualTo(expression.Length));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldSkipQuotedStrings()
        {
            const string expression = "Prefix+\"not, terminator\"";
            SourceReader source = new(new StringReader(expression + " next"));

            ReadOnlySpan<char> value = ValueToken.ReadExpression(source, 0, s_attributeTerminators, out int tokenEnd);

            Assert.That(value.ToString(), Is.EqualTo(expression));
            Assert.That(tokenEnd, Is.EqualTo(expression.Length));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldThrowForUnclosedNestedExpression()
        {
            const string input = "items[0 next";
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => ValueToken.ReadExpression(source, 0, s_attributeTerminators, out _)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [TestCase(" value")]
        [TestCase(",value")]
        [TestCase(")value")]
        public static void ReadExpression_ShouldThrowForTerminatorAtStart(string input)
        {
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => ValueToken.ReadExpression(source, 0, s_attributeTerminators, out _)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
