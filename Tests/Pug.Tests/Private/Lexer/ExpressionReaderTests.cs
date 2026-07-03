/********************************************************************************
* ExpressionReaderTests.cs                                                      *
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
    internal sealed class ExpressionReaderTests
    {
        private static readonly char[] s_attributeTerminators = [' ', '\t', '\r', '\n', ')', ','];

        [Test]
        public static void TryReadQuoted_ShouldReadUntilUnescapedQuote()
        {
            const string input = "\"She said \\\"hi\\\"\" next";
            SourceReader source = new(new StringReader(input));

            Assert.That(ExpressionReader.TryReadQuoted(source, 0, out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo("\"She said \\\"hi\\\"\""));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" next", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadQuoted_ShouldCloseQuoteAfterEscapedBackslash()
        {
            const string input = "\"path\\\\\" tail";
            SourceReader source = new(new StringReader(input));

            Assert.That(ExpressionReader.TryReadQuoted(source, 0, out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo("\"path\\\\\""));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadQuoted_ShouldReadSingleQuotedString()
        {
            const string input = "'She said \"it\\'s fine\"' next";
            SourceReader source = new(new StringReader(input));

            Assert.That(ExpressionReader.TryReadQuoted(source, 0, out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo("'She said \"it\\'s fine\"'"));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" next", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadQuoted_ShouldRejectUnclosedString()
        {
            const string input = "\"unterminated \\\"";
            SourceReader source = new(new StringReader(input));

            Assert.That(ExpressionReader.TryReadQuoted(source, 0, out ReadOnlySpan<char> value, out int tokenEnd), Is.False);
            Assert.That(value.IsEmpty, Is.True);
            Assert.That(tokenEnd, Is.EqualTo(input.Length));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadQuoted_ShouldRejectMissingOpeningQuote()
        {
            const string input = "name name";
            SourceReader source = new(new StringReader(input));

            Assert.That(ExpressionReader.TryReadQuoted(source, 0, out ReadOnlySpan<char> value, out int tokenEnd), Is.False);
            Assert.That(value.IsEmpty, Is.True);
            Assert.That(tokenEnd, Is.Zero);
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadEnclosed_ShouldReadNestedParenthesesAndBrackets()
        {
            const string input = "(Call(items[GetIndex(\"not ]\")], \"not )\")) tail";
            SourceReader source = new(new StringReader(input));

            Assert.That(ExpressionReader.TryReadEnclosed(source, 0, '(', out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo("Call(items[GetIndex(\"not ]\")], \"not )\")"));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Read(0, tokenEnd).ToString(), Is.EqualTo(input.Substring(0, tokenEnd)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadEnclosed_ShouldRejectUnclosedExpression()
        {
            const string input = "(Call(items[0])";
            SourceReader source = new(new StringReader(input));

            Assert.That(ExpressionReader.TryReadEnclosed(source, 0, '(', out ReadOnlySpan<char> value, out _), Is.False);
            Assert.That(value.IsEmpty, Is.True);
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadBare_ShouldReadUntilTerminator()
        {
            const string input = "isSelected, checked";
            SourceReader source = new(new StringReader(input));

            Assert.That(ExpressionReader.TryReadBare(source, 0, s_attributeTerminators, out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo("isSelected"));
            Assert.That(tokenEnd, Is.EqualTo("isSelected".Length));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadBare_ShouldSkipNestedExpressions()
        {
            const string expression = "items[GetIndex(\" \")].ToString()";
            SourceReader source = new(new StringReader(expression + " next"));

            Assert.That(ExpressionReader.TryReadBare(source, 0, s_attributeTerminators, out ReadOnlySpan<char> value, out int tokenEnd), Is.True);
            Assert.That(value.ToString(), Is.EqualTo(expression));
            Assert.That(tokenEnd, Is.EqualTo(expression.Length));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryReadBare_ShouldRejectUnclosedNestedExpression()
        {
            const string input = "items[0 next";
            SourceReader source = new(new StringReader(input));

            Assert.That(ExpressionReader.TryReadBare(source, 0, s_attributeTerminators, out ReadOnlySpan<char> value, out _), Is.False);
            Assert.That(value.IsEmpty, Is.True);
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [TestCase(" value")]
        [TestCase(",value")]
        [TestCase(")value")]
        public static void TryReadBare_ShouldRejectTerminatorAtStart(string input)
        {
            SourceReader source = new(new StringReader(input));

            Assert.That(ExpressionReader.TryReadBare(source, 0, s_attributeTerminators, out ReadOnlySpan<char> value, out int tokenEnd), Is.False);
            Assert.That(value.IsEmpty, Is.True);
            Assert.That(tokenEnd, Is.Zero);
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
