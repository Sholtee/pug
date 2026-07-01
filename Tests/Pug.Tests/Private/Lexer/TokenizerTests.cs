/********************************************************************************
* TokenizerTests.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class TokenizerTests
    {
        [Test]
        public static void GetSupportedTokenTypes_ShouldReturnDefaultModeRegistrations()
        {
            Assert.That(
                Tokenizer.GetSupportedTokenTypes(LexerMode.Default),
                Is.EqualTo(new[]
                {
                    typeof(EosToken),
                    typeof(IndentToken),
                    typeof(NewlineToken),
                    typeof(OutdentToken)
                }));
        }

        [Test]
        public static void GetSupportedTokenTypes_ShouldReturnStatementModeRegistrations()
        {
            Assert.That(
                Tokenizer.GetSupportedTokenTypes(LexerMode.Statement),
                Is.EqualTo(new[]
                {
                    typeof(BlockToken),
                    typeof(BlockCodeToken),
                    typeof(CallToken),
                    typeof(MixinToken),
                    typeof(CaseToken),
                    typeof(ClassToken),
                    typeof(CodeToken),
                    typeof(CodeStatementToken),
                    typeof(CommentToken),
                    typeof(DefaultToken),
                    typeof(DoctypeToken),
                    typeof(EachToken),
                    typeof(EachOfToken),
                    typeof(ElseIfToken),
                    typeof(ElseToken),
                    typeof(ExtendsToken),
                    typeof(FilterToken),
                    typeof(IdToken),
                    typeof(IfToken),
                    typeof(IncludeToken),
                    typeof(InterpolationToken),
                    typeof(MixinBlockToken),
                    typeof(TagToken),
                    typeof(TextHtmlToken),
                    typeof(TextToken),
                    typeof(WhenToken),
                    typeof(WhileToken),
                    typeof(YieldToken)
                }));
        }

        [Test]
        public static void GetSupportedTokenTypes_ShouldReturnTagModeRegistrations()
        {
            Assert.That(
                Tokenizer.GetSupportedTokenTypes(LexerMode.Tag),
                Is.EqualTo(new[]
                {
                    typeof(ColonToken),
                    typeof(AndAttributesToken),
                    typeof(ClassToken),
                    typeof(CodeToken),
                    typeof(DotToken),
                    typeof(EosToken),
                    typeof(IdToken),
                    typeof(InterpolatedCodeToken),
                    typeof(NewlineToken),
                    typeof(SlashToken),
                    typeof(StartAttributesToken),
                    typeof(StartPipelessTextToken),
                    typeof(StartPugInterpolationToken),
                    typeof(TextToken)
                }));
        }

        [Test]
        public static void GetSupportedTokenTypes_ShouldReturnPathModeRegistrations()
        {
            Assert.That(
                Tokenizer.GetSupportedTokenTypes(LexerMode.Path),
                Is.EqualTo(new[] { typeof(PathToken), typeof(EosToken), typeof(NewlineToken) }));
        }

        [Test]
        public static void GetSupportedTokenTypes_ShouldReturnAttributesModeRegistrations()
        {
            Assert.That(
                Tokenizer.GetSupportedTokenTypes(LexerMode.Attributes),
                Is.EqualTo(new[] { typeof(AttributeToken), typeof(AndAttributesToken), typeof(EndAttributesToken) }));
        }

        [Test]
        public static void GetSupportedTokenTypes_ShouldReturnPipelessTextModeRegistrations()
        {
            Assert.That(
                Tokenizer.GetSupportedTokenTypes(LexerMode.PipelessText),
                Is.EqualTo(new[]
                {
                    typeof(TextToken),
                    typeof(NewlineToken),
                    typeof(InterpolatedCodeToken),
                    typeof(StartPugInterpolationToken),
                    typeof(EndPipelessTextToken)
                }));
        }

        [Test]
        public static void GetSupportedTokenTypes_ShouldReturnPugInterpolationModeRegistrations()
        {
            Assert.That(
                Tokenizer.GetSupportedTokenTypes(LexerMode.PugInterpolation),
                Is.EqualTo(new[] { typeof(EndPugInterpolationToken) }));
        }

        [Test]
        public static void GetSupportedTokenTypes_ShouldReturnPipelessTextPugInterpolationModeRegistrations()
        {
            Assert.That(
                Tokenizer.GetSupportedTokenTypes(LexerMode.PipelessTextPugInterpolation),
                Is.EqualTo(new[] { typeof(EndPugInterpolationToken) }));
        }

        [Test]
        public static void TryTokenize_ShouldThrowWhenCurrentModeRejectsInput()
        {
            SourceReader source = new(new StringReader("class=\"value\""));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => Tokenizer.TryTokenize(source, LexerMode.PugInterpolation).ToArray()
            )!;
            Assert.That(error.Message, Does.Contain(nameof(TokenKind.EndPugInterpolation)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldThrowWithDefaultAndStatementExpectedTokensWhenDefaultRejectsInput()
        {
            SourceReader source = new(new StringReader("?"));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => Tokenizer.TryTokenize(source).ToArray()
            )!;
            Assert.That(error.Message, Does.Contain(nameof(TokenKind.Block)));
            Assert.That(error.Message, Does.Contain(nameof(TokenKind.Yield)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(source.Read(0, 1).ToString(), Is.EqualTo("?"));
        }

        [Test]
        public static void TryTokenize_ShouldDistinguishBareDashBlockCodeFromInlineDashCode()
        {
            // BlockCodeToken and CodeStatementToken both start with '-'; registration order keeps bare '-' distinct from '- ...'.
            AssertTokenize(
                "-\n",
                new BlockCodeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 2)
                },
                new Location(1, 2));
            AssertTokenize(
                "- var x = 10",
                new CodeStatementToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 13),
                    Value = "var x = 10"
                },
                new Location(1, 13));
            AssertTokenize(
                "= title",
                new CodeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 8),
                    Value = "title",
                    IsRendered = true,
                    MustEscape = true
                },
                new Location(1, 8));

            static void AssertTokenize(string input, Token expectedToken, Location expectedLocation)
            {
                SourceReader source = new(new StringReader(input));

                Token token = Tokenizer.TryTokenize(source, LexerMode.Statement).First();

                Assert.That(token, Is.EqualTo(expectedToken));
                Assert.That(source.Location, Is.EqualTo(expectedLocation));
            }
        }

        [Test]
        public static void TryTokenize_ShouldCommit()
        {
            SourceReader source = new(new StringReader(":  strong"));

            Token token = Tokenizer.TryTokenize(source, LexerMode.Tag).First();

            Assert.That(
                token,
                Is.EqualTo(new ColonToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 4)
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 4)));
        }
    }
}
