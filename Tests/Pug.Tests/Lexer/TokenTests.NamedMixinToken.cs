/********************************************************************************
* TokenTests.NamedMixinToken.cs                                                 *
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
    internal sealed class NamedMixinTokenTests : TokenTest
    {
        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldPreserveContinuedArgumentSpans(string lineBreak)
        {
            string[] expected = ["first", "second", "third"];
            string input = $"+list(first, `{lineBreak}  second, `{lineBreak}  third): p body";
            using SourceReader source = new(new StringReader(input));

            CallToken token = (CallToken) AssertTokenizes<CallToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token.ArgumentExpressions.Select(static argument => argument.Syntax.ToString()),
                        Is.EqualTo(expected)
                    );
                    Assert.That
                    (
                        token.ArgumentExpressions.Select(static argument => argument.SourceSpan),
                        Is.EqualTo
                        (
                            new SourceSpan?[]
                            {
                                new(source.Document, new SourceLocation(1, 7), new SourceLocation(1, 12)),
                                new(source.Document, new SourceLocation(2, 3), new SourceLocation(2, 9)),
                                new(source.Document, new SourceLocation(3, 3), new SourceLocation(3, 8))
                            }
                        )
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(3, 9)));
                    Assert.That(source.Peek(0), Is.EqualTo(':'));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldPreserveContinuedDefaultValueSpans(string lineBreak)
        {
            string[] expected = ["42", "\"x\""];
            string input = $"mixin list(int count = `{lineBreak}  42, string label = `{lineBreak}  \"x\")";
            using SourceReader source = new(new StringReader(input));

            MixinToken token = (MixinToken) AssertTokenizes<MixinToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token.ParameterDefaults.Select(static value => value?.Syntax.ToString()),
                        Is.EqualTo(expected)
                    );
                    Assert.That
                    (
                        token.ParameterDefaults.Select(static value => value?.SourceSpan),
                        Is.EqualTo
                        (
                            new SourceSpan?[]
                            {
                                new(source.Document, new SourceLocation(2, 3), new SourceLocation(2, 5)),
                                new(source.Document, new SourceLocation(3, 3), new SourceLocation(3, 6))
                            }
                        )
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(3, 7)));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldLocateMissingClosingParenthesisAfterContinuation(string lineBreak)
        {
            string input = $"+list(first, `{lineBreak}  second";
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<CallToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Code, Is.EqualTo("PUG005"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 9)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void Lexer_ShouldKeepCallerBlockIndentationAfterContinuedArguments(string lineBreak)
        {
            string input = $"+list(first, `{lineBreak}    second){lineBreak}  p body";
            using SourceReader source = new(new StringReader(input));

            Token[] tokens = Tokenize(source);

            Assert.That
            (
                tokens.Select(static token => token.GetType()),
                Is.EqualTo
                (
                    new[]
                    {
                        typeof(CallToken),
                        typeof(IndentToken),
                        typeof(TagToken),
                        typeof(StartTextToken),
                        typeof(TextToken),
                        typeof(OutdentToken),
                        typeof(EosToken)
                    }
                )
            );
        }
    }
}
