/********************************************************************************
* TokenizationResultTests.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class TokenizationResultTests
    {
        [Test]
        public static void TryTokenize_CompositeNoMatchShouldFallThroughWithUnchangedInputAndOutput()
        {
            using SourceReader source = new(new StringReader("body"));
            DiagnosticBag diagnostics = new();
            LexerState state = new(source, diagnostics);
            List<Token> tokens = [];
            LexerMode mode = new(), declinedContinuation = new(), matchedContinuation = new();
            bool fallbackCalled = false;

            mode.RegisterComposite(static (_, _) => TokenizationResult.NoMatch, declinedContinuation);
            mode.RegisterComposite
            (
                (fallbackState, output) =>
                {
                    fallbackCalled = true;
                    Assert.Multiple
                    (
                        () =>
                        {
                            Assert.That(fallbackState.Source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                            Assert.That(fallbackState.Source.Read(0, 4).ToString(), Is.EqualTo("body"));
                            Assert.That(output, Is.Empty);
                            Assert.That(fallbackState.Diagnostics.Count, Is.Zero);
                        }
                    );

                    TokenizationResult result = TextToken.TryTokenize(fallbackState, out TextToken token);
                    output.Add(token);
                    return result;
                },
                matchedContinuation
            );

            TokenizationResult result = mode.TryTokenize(state, tokens, out LexerMode nextMode);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(fallbackCalled, Is.True);
                    Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
                    Assert.That(nextMode, Is.SameAs(matchedContinuation));
                    Assert.That(tokens, Has.Count.EqualTo(1));
                    Assert.That(tokens[0], Is.TypeOf<TextToken>());
                    Assert.That(((TextToken) tokens[0]).Value, Is.EqualTo("body"));
                    Assert.That(diagnostics.Count, Is.Zero);
                }
            );
        }

        [Test]
        public static void Tokenize_CompositeMatchedWithErrorsShouldAcceptOutputAndFollowItsContinuation()
        {
            using SourceReader source = new(new StringReader("xy"));
            DiagnosticBag diagnostics = new();
            SourceDiagnostic diagnostic = new("Composite token error", SourceDiagnosticSeverity.Error, source.Location, source.Document);
            TextToken? first = null, second = null;
            int continuationCalls = 0, fallbackCalls = 0;
            LexerMode mode = new(), continuation = new();

            continuation.RegisterComposite
            (
                (state, output) =>
                {
                    continuationCalls++;
                    return EosToken.TryTokenize(state, output);
                },
                continuation
            );
            mode.RegisterComposite
            (
                (state, output) =>
                {
                    state.Diagnostics.Add(diagnostic);
                    first = new TextToken
                    {
                        Value = "x",
                        Diagnostics = [diagnostic],
                        SourceSpan = new(state.Source.Document, state.Source.Location, state.Source.Consume(1))
                    };
                    second = new TextToken
                    {
                        Value = "y",
                        SourceSpan = new(state.Source.Document, state.Source.Location, state.Source.Consume(1))
                    };
                    output.Add(first);
                    output.Add(second);
                    return TokenizationResult.Matched;
                },
                continuation
            );
            mode.RegisterComposite
            (
                (_, _) =>
                {
                    fallbackCalls++;
                    return TokenizationResult.NoMatch;
                },
                mode
            );

            Token[] tokens = Lexer.Tokenize(source, mode, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens, Has.Length.EqualTo(3));
                    Assert.That(tokens[0], Is.SameAs(first));
                    Assert.That(tokens[1], Is.SameAs(second));
                    Assert.That(tokens[2], Is.TypeOf<EosToken>());
                    Assert.That(first!.HasErrors, Is.True);
                    Assert.That(continuationCalls, Is.EqualTo(1));
                    Assert.That(fallbackCalls, Is.Zero);
                    Assert.That(diagnostics.Count, Is.EqualTo(1));
                    Assert.That(diagnostics.ToReadOnlyList()[0], Is.SameAs(diagnostic));
                }
            );
        }

        [Test]
        public static void Tokenize_CompositeErrorShouldRecoverWithoutAcceptingPartialOutputOrTryingFallback()
        {
            using SourceReader source = new(new StringReader("broken\np ok"));
            DiagnosticBag diagnostics = new();
            SourceDiagnostic diagnostic = new("Composite recognition error", SourceDiagnosticSeverity.Error, source.Location, source.Document);
            TextToken? partial = null;
            int continuationCalls = 0, fallbackCalls = 0;
            LexerMode mode = new(), continuation = new();

            continuation.RegisterComposite
            (
                (state, output) =>
                {
                    continuationCalls++;
                    return EosToken.TryTokenize(state, output);
                },
                continuation
            );
            mode.RegisterComposite
            (
                (state, output) =>
                {
                    TextToken.TryTokenize(state, out TextToken token);
                    partial = token;
                    output.Add(token);
                    state.Diagnostics.Add(diagnostic);
                    return TokenizationResult.Error;
                },
                continuation
            );
            mode.RegisterComposite
            (
                (_, _) =>
                {
                    fallbackCalls++;
                    return TokenizationResult.NoMatch;
                },
                mode
            );

            Token[] tokens = Lexer.Tokenize(source, mode, diagnostics).ToArray();
            ErrorToken recovered = tokens.OfType<ErrorToken>().Single();
            string[] expectedText = ["ok"];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens[0], Is.SameAs(recovered));
                    Assert.That(tokens, Does.Not.Contain(partial));
                    Assert.That(tokens.OfType<TextToken>().Select(token => token.Value), Is.EqualTo(expectedText));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                    Assert.That(recovered.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(recovered.Diagnostics[0], Is.SameAs(diagnostic));
                    Assert.That(diagnostics.Count, Is.EqualTo(1));
                    Assert.That(diagnostics.ToReadOnlyList()[0], Is.SameAs(diagnostic));
                    Assert.That(continuationCalls, Is.Zero);
                    Assert.That(fallbackCalls, Is.Zero);
                }
            );
        }
    }
}
