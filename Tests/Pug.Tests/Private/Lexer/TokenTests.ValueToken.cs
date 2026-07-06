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

    [TestFixture]
    internal sealed class ValueTokenTests
    {
        private static readonly char[] s_attributeTerminators = [' ', '\t', '\r', '\n', ')', ','];

        [Test]
        public static void TryReadString_ShouldReadUntilUnescapedQuote()
        {
            const string input = "\"She said \\\"hi\\\"\" next";
            SourceReader source = new(new StringReader(input));

            Assert.That(ValueToken.TryReadString(source, 0, out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo("\"She said \\\"hi\\\"\""));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" next", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadString_ShouldCloseQuoteAfterEscapedBackslash()
        {
            const string input = "\"path\\\\\" tail";
            SourceReader source = new(new StringReader(input));

            Assert.That(ValueToken.TryReadString(source, 0, out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo("\"path\\\\\""));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadString_ShouldReadSingleQuotedString()
        {
            const string input = "'She said \"it\\'s fine\"' next";
            SourceReader source = new(new StringReader(input));

            Assert.That(ValueToken.TryReadString(source, 0, out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo("'She said \"it\\'s fine\"'"));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" next", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadString_ShouldRejectUnclosedString()
        {
            const string input = "\"unterminated \\\"";
            SourceReader source = new(new StringReader(input));

            Assert.That(ValueToken.TryReadString(source, 0, out ReadOnlySpan<char> value, out int tokenEnd), Is.False);
            Assert.That(value.IsEmpty, Is.True);
            Assert.That(tokenEnd, Is.EqualTo(input.Length));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadString_ShouldRejectMissingOpeningQuote()
        {
            const string input = "name name";
            SourceReader source = new(new StringReader(input));

            Assert.That(ValueToken.TryReadString(source, 0, out ReadOnlySpan<char> value, out int tokenEnd), Is.False);
            Assert.That(value.IsEmpty, Is.True);
            Assert.That(tokenEnd, Is.Zero);
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadEnclosedExpression_ShouldReadNestedDelimiters()
        {
            const string input = "(Call(items[GetIndex(\"not ]\")], new[] { \"not }\" }, \"not )\")) tail";
            SourceReader source = new(new StringReader(input));

            Assert.That(ValueToken.TryReadEnclosedExpression(source, 0, out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo("Call(items[GetIndex(\"not ]\")], new[] { \"not }\" }, \"not )\")"));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Read(0, tokenEnd).ToString(), Is.EqualTo(input.Substring(0, tokenEnd)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadEnclosedExpression_ShouldRejectUnclosedExpression()
        {
            const string input = "(Call(items[0])";
            SourceReader source = new(new StringReader(input));

            Assert.That(ValueToken.TryReadEnclosedExpression(source, 0, out ReadOnlySpan<char> value, out _), Is.False);
            Assert.That(value.IsEmpty, Is.True);
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadEnclosedExpression_ShouldReadBraceExpression()
        {
            const string input = "{new { Text = \"not }\" }} tail";
            SourceReader source = new(new StringReader(input));

            Assert.That(ValueToken.TryReadEnclosedExpression(source, 0, out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo("new { Text = \"not }\" }"));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldReadUntilTerminator()
        {
            const string input = "isSelected, checked";
            SourceReader source = new(new StringReader(input));

            Assert.That(ValueToken.TryReadExpression(source, 0, s_attributeTerminators, out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo("isSelected"));
            Assert.That(tokenEnd, Is.EqualTo("isSelected".Length));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldSkipNestedExpressions()
        {
            const string expression = "items[GetIndex(\" \")].ToString()";
            SourceReader source = new(new StringReader(expression + " next"));

            Assert.That(ValueToken.TryReadExpression(source, 0, s_attributeTerminators, out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo(expression));
            Assert.That(tokenEnd, Is.EqualTo(expression.Length));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldSkipQuotedStrings()
        {
            const string expression = "Prefix+\"not, terminator\"";
            SourceReader source = new(new StringReader(expression + " next"));

            Assert.That(ValueToken.TryReadExpression(source, 0, s_attributeTerminators, out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo(expression));
            Assert.That(tokenEnd, Is.EqualTo(expression.Length));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldRejectUnclosedNestedExpression()
        {
            const string input = "items[0 next";
            SourceReader source = new(new StringReader(input));

            Assert.That(ValueToken.TryReadExpression(source, 0, s_attributeTerminators, out ReadOnlySpan<char> value, out _), Is.False);
            Assert.That(value.IsEmpty, Is.True);
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [TestCase(" value")]
        [TestCase(",value")]
        [TestCase(")value")]
        public static void TryReadExpression_ShouldRejectTerminatorAtStart(string input)
        {
            SourceReader source = new(new StringReader(input));

            Assert.That(ValueToken.TryReadExpression(source, 0, s_attributeTerminators, out ReadOnlySpan<char> value, out int tokenEnd), Is.False);
            Assert.That(value.IsEmpty, Is.True);
            Assert.That(tokenEnd, Is.Zero);
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
