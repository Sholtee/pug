/********************************************************************************
* BlockExpansionNormalizerTests.cs                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Moq;
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Lexer;
    using TestUtilities;

    [TestFixture]
    internal sealed class BlockExpansionNormalizerTests
    {
        private static readonly SourceDocument s_document = new("Inline.pug");

        private static Token[] Tokenize(string input)
        {
            using StringReader text = new(input);
            using SourceReader source = new(text, s_document);
            DiagnosticBag diagnostics = new();
            return [.. TestLexer.Default.Tokenize(source, diagnostics)];
        }

        [Test]
        public static void Normalize_ShouldReadOnlyTheRequestedPrefixOnce()
        {
            Token[] tokens = Tokenize("div: p\nfooter");
            Mock<IReadOnlyList<Token>> source = new(MockBehavior.Strict);
            source
                .SetupGet(list => list.Count)
                .Returns(tokens.Length);
            source
                .Setup
                (
                    list => list[It.IsInRange(0, 2, Moq.Range.Inclusive)]
                )
                .Returns((int index) => tokens[index]);

            IEnumerable<Token> normalized = BlockExpansionNormalizer.Normalize(source.Object);

            source.VerifyNoOtherCalls();
            Assert.That(normalized.ElementAt(2), Is.SameAs(tokens[2]));
            source.Verify(list => list[2], Times.Once);
        }

        [Test]
        public static void Normalize_ShouldAnchorLayoutAtTheColonAndFollowingSibling()
        {
            Token[] tokens = Tokenize("main\n  section: p\n    i\n  footer");
            SourceLocation footer = new(4, 3);
            List<Token> expected = [.. tokens];
            expected[3] = new IndentToken { SourceSpan = tokens[3].SourceSpan, Width = 2 };
            expected.Insert
            (
                8,
                new OutdentToken
                {
                    SourceSpan = new SourceSpan(s_document, footer, footer),
                    Width = 2
                }
            );

            Assert.That(BlockExpansionNormalizer.Normalize(tokens), Is.EqualTo(expected));
        }

        [TestCase("if a: if b: p\nelse: i\nelse: b", "if a\n  if b\n    p\n  else\n    i\nelse\n  b")]
        [TestCase("if a: each (int i) in xs: p\nelse: i\nelse: b", "if a\n  each (int i) in xs\n    p\n  else\n    i\nelse\n  b")]
        [TestCase
        (
            "if a: each (int i) in xs: p\n//- inner\nelse: i\n//- outer\nelse: b",
            "if a\n  each (int i) in xs\n    p\n  //- inner\n  else\n    i\n//- outer\nelse\n  b"
        )]
        [TestCase("if a: div: each (int i) in xs\nelse if b: p", "if a\n  div\n    each (int i) in xs\nelse if b\n  p")]
        [TestCase("div: each (int i) in xs\nelse if b: p", "div\n  each (int i) in xs\n  else if b\n    p")]
        // The malformed each produces only an error token. Outer owners can claim neither, one, or both branch kinds.
        [TestCase("div: each bad\nelse: p", "div\n  each bad\n  else\n    p")]
        [TestCase("each (int x) in xs: each bad\nelse if b: p\nelse: i", "each (int x) in xs\n  each bad\n  else if b\n    p\nelse\n  i")]
        [TestCase("if a: div: each bad\nelse if b: p\nelse: i", "if a\n  div\n    each bad\nelse if b\n  p\nelse\n  i")]
        [TestCase("if a: ?\n//- note\nelse: b", "if a\n  ?\n//- note\nelse\n  b")]
        // Only a missing section list can claim misplaced labels at the expansion's depth.
        [TestCase("if a: case 0\nwhen 1: p\ndefault: i\nelse: b", "if a\n  case 0\n  when 1\n    p\n  default\n    i\nelse\n  b")]
        [TestCase("if a: case 0\n//- note\nwhen 1: p\nelse: b", "if a\n  case 0\n  //- note\n  when 1\n    p\nelse\n  b")]
        [TestCase("div: case 0\n  default: p\nwhen 1: i", "div\n  case 0\n    default\n      p\nwhen 1\n  i")]
        [TestCase
        (
            "case 0\n  when 1: if a: p\n  //- note\n  else: b",
            "case 0\n  when 1\n    if a\n      p\n    //- note\n    else\n      b"
        )]
        // A real case keeps its own labels, even if the preceding statement is an invalid section.
        [TestCase("case 0\n  p: case 1\n  when 2: b", "case 0\n  p\n    case 1\n  when 2\n    b")]
        [TestCase("case 0\n  when 1: case 1\n  //- note\n  default: b", "case 0\n  when 1\n    case 1\n  //- note\n  default\n    b")]
        [TestCase("case 0\n  p: ?\n  default: b", "case 0\n  p\n    ?\n  default\n    b")]
        // The enclosing case has no claim on a label deeper inside a section body.
        [TestCase("case 0\n  when 0\n    div: case 1\n    when 1: p", "case 0\n  when 0\n    div\n      case 1\n      when 1\n        p")]
        // The first else introduces another conditional even though the preceding if has no body.
        [TestCase
        (
            """
            if true: if false
            else: if true: p Nested
            else: p NestedFallback
            else: div#one#two
            p#a#b
            """,
            """
            if true
              if false
              else
                if true
                  p Nested
                else
                  p NestedFallback
            else
              div#one#two
            p#a#b
            """
        )]
        public static void Normalize_ShouldMatchIndentedBranchOwnership(string inline, string indented)
        {
            IEnumerable<Token> normalized = BlockExpansionNormalizer.Normalize
            (
                Tokenize(inline)
            );

            Assert.That(Structure(normalized), Is.EqualTo(Structure(Tokenize(indented))));

            // A physical outdent replaces the newline separating two inline statements.
            static IEnumerable<Type> Structure(IEnumerable<Token> tokens) => tokens
                .Where(static token => token is not NewlineToken)
                .Select(static token => token.GetType());
        }

        [TestCase("]")]
        [TestCase("")]
        public static void Normalize_ShouldCloseOnlyTheInnerExpansionAtTheInterpolationBoundary(string end)
        {
            Token[] tokens = Tokenize($"div: p #[strong: em{end}\nfooter: p");
            IEnumerable<Type> layout = BlockExpansionNormalizer.Normalize(tokens)
                .Where(static token => token is LayoutToken or ColonToken or EndTagInterpolationToken)
                .Select(static token => token.GetType());

            Assert.That
            (
                layout,
                Is.EqualTo(new[]
                {
                    typeof(IndentToken), typeof(IndentToken), typeof(OutdentToken), typeof(EndTagInterpolationToken),
                    typeof(NewlineToken), typeof(OutdentToken), typeof(IndentToken), typeof(OutdentToken)
                })
            );
        }

        [Test]
        public static void Normalize_ShouldKeepAnEmptyExpansionForDiagnosis()
        {
            Token[] tokens = [new ColonToken { SourceSpan = default }, new EosToken { SourceSpan = default }];

            Assert.That(BlockExpansionNormalizer.Normalize(tokens), Is.EqualTo(tokens));
        }
    }
}
