/********************************************************************************
* LexerTests.Recovery.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using Moq;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using TestUtilities;

    internal sealed partial class LexerTests
    {
        // ?
        //   ?
        // ?
        //
        // Advancing once processes the first damaged statement and its indented content. Leave the
        // final statement unread and defer its diagnostic until enumeration advances again.
        [Test]
        public static void Tokenize_RecoveryShouldDeferNextStatement()
        {
            using SourceReader source = new(new StringReader("?\n  ?\n?"));
            DiagnosticBag diagnostics = new();
            using IEnumerator<Token> tokens = TestLexer.Default.Tokenize(source, diagnostics).GetEnumerator();

            Assert.That(tokens.MoveNext(), Is.True);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 4)));
                    Assert.That(source.Peek(0), Is.EqualTo('\n'));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
        }

        // ?
        //   if (
        //     each invalid
        //   #{broken
        //
        // p Valid
        //
        // A stray character makes the outer statement unreadable. Treat its indented contents as
        // one damaged region, without separate tokens or diagnostics for the broken nested statements.
        [Test]
        public static void Tokenize_RecoveryShouldKeepNestedContentOpaque()
        {
            SourceDocument document = new("Recovery.pug");
            using SourceReader source = new(new StringReader("?\n  if (\n    each invalid\n  #{broken\n\np Valid"), document);
            DiagnosticBag diagnostics = new();

            Token[] tokens = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.OfType<ErrorToken>().Single().SourceSpan, Is.EqualTo(new SourceSpan(document, new SourceLocation(1, 1), new SourceLocation(5, 1))));
                    Assert.That(tokens.Where(token => token.SourceSpan.Start.Line is >= 2 and <= 4), Is.Empty);
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
        }

        // if items[0
        // p Valid
        //
        // An unfinished expression still identifies an if statement. Keep its typed token and
        // expression diagnostic, then tokenize p Valid normally. Variants omit the expression or
        // use unless, else if, case, when, while, or each.
        [TestCase("if", typeof(ConditionToken))]
        [TestCase("if items[0", typeof(ConditionToken))]
        [TestCase("unless", typeof(ConditionToken))]
        [TestCase("unless items[0", typeof(ConditionToken))]
        [TestCase("else if", typeof(ElseIfToken))]
        [TestCase("else if items[0", typeof(ElseIfToken))]
        [TestCase("case", typeof(CaseToken))]
        [TestCase("case items[0", typeof(CaseToken))]
        [TestCase("when", typeof(WhenToken))]
        [TestCase("when items[0", typeof(WhenToken))]
        [TestCase("while", typeof(WhileToken))]
        [TestCase("while items[0", typeof(WhileToken))]
        [TestCase("each (Item item) in", typeof(EachToken))]
        [TestCase("each (Item item) in items[0", typeof(EachToken))]
        public static void Tokenize_ShouldRetainInvalidExpressionTokens(string statement, Type expectedType)
        {
            using SourceReader source = new(new StringReader(statement + "\np Valid"));
            DiagnosticBag diagnostics = new();

            Token[] tokens = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens[0], Is.TypeOf(expectedType));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(tokens.OfType<ErrorToken>(), Is.Empty);
                    Assert.That
                    (
                        tokens.Skip(1).Select(static token => token.GetType()),
                        Is.EqualTo(new[] { typeof(NewlineToken), typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(EosToken) })
                    );
                    Assert.That(tokens.OfType<TextToken>().Single().Value, Is.EqualTo("Valid"));
                }
            );
        }

        // if
        // ?
        // if
        //
        // Two recognizable statements lack conditions, with an unreadable statement between them.
        // Report all three lexer errors in source order against the same document.
        [Test]
        public static void Tokenize_ShouldCollectDiagnosticsAcrossRecognizedAndRecoveredStatements()
        {
            SourceDocument document = new("Recovery.pug");
            using SourceReader source = new(new StringReader("if\n?\nif"), document);
            DiagnosticBag diagnostics = new();

            _ = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 1, 2, 3 }));
                    Assert.That(diagnostics.All(diagnostic => ReferenceEquals(diagnostic.Document, document)), Is.True);
                    Assert.That(diagnostics.All(diagnostic => diagnostic.Origin is DiagnosticOrigin.Lexer), Is.True);
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(3));
                }
            );
        }

        // section
        //   p.
        //     first
        //    <tab>broken
        //   p After
        // ?
        // p Tail
        //
        // Here <tab> follows three spaces, creating mixed indentation. Recover through the damaged
        // block without swallowing p After; also diagnose ? and keep p Tail. Pipeless text has consumed
        // its first content line when indentation fails; comment and code variants use lookahead.
        [TestCase("p.", 3)]
        [TestCase("// comment", 2)]
        [TestCase("//- comment", 2)]
        [TestCase("-", 2)]
        public static void Tokenize_ShouldResumeAfterInvalidMultilineIndentation(string statement, int errorLine)
        {
            SourceDocument document = new("Recovery.pug");
            using SourceReader source = new(new StringReader($"section\n  {statement}\n    first\n   \tbroken\n  p After\n?\np Tail"), document);
            DiagnosticBag diagnostics = new();

            Token[] tokens = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        tokens.OfType<ErrorToken>().Select(static token => token.SourceSpan),
                        Is.EqualTo
                        (
                            new[]
                            {
                                new SourceSpan(document, new SourceLocation(errorLine, 3), new SourceLocation(4, 11)),
                                new SourceSpan(document, new SourceLocation(6, 1), new SourceLocation(6, 2))
                            }
                        )
                    );
                    Assert.That
                    (
                        tokens.SkipWhile(static token => token is not ErrorToken).Select(static token => token.GetType()),
                        Is.EqualTo
                        (
                            new[]
                            {
                                typeof(ErrorToken), typeof(NewlineToken),
                                typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(OutdentToken),
                                typeof(ErrorToken), typeof(NewlineToken),
                                typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(EosToken)
                            }
                        )
                    );
                    Assert.That(tokens.OfType<TextToken>().Select(static token => token.Value), Is.EqualTo(new[] { "After", "Tail" }));
                    Assert.That(tokens.OfType<IndentToken>().Select(static token => token.Width), Is.EqualTo(new[] { 2 }));
                    Assert.That(tokens.OfType<OutdentToken>().Select(static token => token.Width), Is.EqualTo(new[] { 0 }));
                    Assert.That
                    (
                        diagnostics.Select(static diagnostic => diagnostic.Location),
                        Is.EqualTo(new[] { new SourceLocation(4, 4), new SourceLocation(6, 1) })
                    );
                    Assert.That(diagnostics.All(diagnostic => ReferenceEquals(diagnostic.Document, document)), Is.True);
                    Assert.That(diagnostics.All(static diagnostic => diagnostic.Origin is DiagnosticOrigin.Lexer), Is.True);
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(2));
                }
            );
        }

        // ?
        //   damaged
        // p Valid
        //
        // The reader injects cancellation while recovery inspects the nested line's indentation.
        // Propagate the caller's token before yielding anything or consuming the nested content.
        [Test]
        public static void Tokenize_CancelledRecoveryShouldThrowBeforeYielding()
        {
            using CancellationTokenSource cancellation = new();
            using StringReader text = new("?\n  damaged\np Valid");
            Mock<TextReader> reader = new();
            reader
                .Setup(static source => source.Read(It.IsAny<char[]>(), It.IsAny<int>(), It.IsAny<int>()))
                .Returns
                (
                    (char[] buffer, int index, int count) =>
                    {
                        int read = text.Read(buffer, index, Math.Min(count, 1));
                        if (read > 0 && buffer[index] == 'd')
                            cancellation.Cancel();
                        return read;
                    }
                );
            using SourceReader source = new(reader.Object);
            LexerMode mode = new LexerMode().Register<IdToken>(IdToken.TryTokenize);
            using IEnumerator<Token> tokens = TestLexer.Default.Tokenize(source, mode, new DiagnosticBag(), cancellationToken: cancellation.Token).GetEnumerator();

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => tokens.MoveNext())!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(cancellation.Token));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
                }
            );
        }
    }
}
