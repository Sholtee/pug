/********************************************************************************
* TokenSliceTests.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class TokenSliceTests
    {
        private static readonly SourceDocument s_page = new("Page.pug");

        private static readonly IndentToken s_indent = new() { Width = 2, SourceSpan = Span(1, 3) };

        private static readonly TagToken s_tag = new() { Value = "p", SourceSpan = Span(3, 4) };

        private static readonly NewlineToken s_newline = new() { SourceSpan = s_tag.SourceSpan };

        private static readonly ImmutableArray<Token> s_tokens =
        [
            new NewlineToken { SourceSpan = default },
            s_indent,
            s_tag,
            new EosToken { SourceSpan = default }
        ];

        private static SourceSpan Span(int start, int end) => new
        (
            s_page,
            new SourceLocation(2, start),
            new SourceLocation(2, end)
        );

        [Test]
        public static void Default_ShouldContributeNothing()
        {
            TokenSlice slice = default;
            List<Token> output = [];

            slice.AppendTo(output, default);

            Assert.That(slice.Count, Is.Zero);
            Assert.That(output, Is.Empty);
        }

        [TestCase(0, 2)]
        [TestCase(3, 5)]
        public static void AppendTo_ShouldCopyOnlySelectedRangeAtRequestedIndentation(int offset, int expectedWidth)
        {
            TokenSlice slice = new(s_tokens, 1, 3, offset);
            ImmutableArray<Token>.Builder output = ImmutableArray.CreateBuilder<Token>();
            output.Add(s_tag);

            slice.AppendTo(output, default);

            Token[] expected = [s_tag, s_indent with { Width = expectedWidth }, s_tag];
            Assert.That(slice.Count, Is.EqualTo(2));
            Assert.That(output, Is.EqualTo(expected));
        }

        [Test]
        public static void AppendTo_ShouldMapTrailingNewlineToSuppliedSource()
        {
            TokenSlice slice = new(s_tokens, 1, 2, trailingNewlineSource: s_tag);
            List<Token> output = [];

            slice.AppendTo(output, default);

            Token[] expected = [s_indent, s_newline];
            Assert.That(slice.Count, Is.EqualTo(2));
            Assert.That(output, Is.EqualTo(expected));
        }

        [TestCase(0)]
        [TestCase(3)]
        public static void AppendTo_ShouldCheckCancellationBeforeCopyingTokens(int offset)
        {
            TokenSlice slice = new(s_tokens, 1, 3, offset);
            ImmutableArray<Token>.Builder output = ImmutableArray.CreateBuilder<Token>();
            CancellationToken cancellation = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => slice.AppendTo(output, cancellation)
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellation));
            Assert.That(output, Is.Empty);
        }

        [Test]
        public static void Error_ShouldPreserveErrorAndNewlineSpans()
        {
            TokenSlice slice = TokenSlice.Error(s_indent.SourceSpan, s_tag);
            List<Token> output = [];

            slice.AppendTo(output, default);

            Token[] expected = [new ErrorToken { SourceSpan = s_indent.SourceSpan }, s_newline];
            Assert.That(slice.Count, Is.EqualTo(2));
            Assert.That(output, Is.EqualTo(expected));
        }
    }
}
