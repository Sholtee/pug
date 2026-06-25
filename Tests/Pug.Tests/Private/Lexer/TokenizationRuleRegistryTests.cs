/********************************************************************************
* TokenizationRuleRegistryTests.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class TokenizationRuleRegistryTests
    {
        [Test]
        public static void GetSupportedTokenTypes_ShouldReturnDefaultModeRegistrations()
        {
            Assert.That(
                TokenizationRuleRegistry.GetSupportedTokenTypes(LexerMode.Default),
                Is.EqualTo(new[]
                {
                    typeof(ColonToken),
                    typeof(AndAttributesToken),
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
                    typeof(DotToken),
                    typeof(EachToken),
                    typeof(EachOfToken),
                    typeof(ElseIfToken),
                    typeof(ElseToken),
                    typeof(EosToken),
                    typeof(ExtendsToken),
                    typeof(FilterToken),
                    typeof(IdToken),
                    typeof(IfToken),
                    typeof(IncludeToken),
                    typeof(IndentToken),
                    typeof(InterpolatedCodeToken),
                    typeof(InterpolationToken),
                    typeof(MixinBlockToken),
                    typeof(NewlineToken),
                    typeof(OutdentToken),
                    typeof(PathToken),
                    typeof(SlashToken),
                    typeof(StartAttributesToken),
                    typeof(StartPipelessTextToken),
                    typeof(StartPugInterpolationToken),
                    typeof(TagToken),
                    typeof(TextHtmlToken),
                    typeof(TextToken),
                    typeof(WhenToken),
                    typeof(WhileToken),
                    typeof(YieldToken)
                }));
        }

        [Test]
        public static void GetSupportedTokenTypes_ShouldReturnModeSpecificRegistrations()
        {
            Assert.That(
                TokenizationRuleRegistry.GetSupportedTokenTypes(LexerMode.Attributes),
                Is.EqualTo(new[] { typeof(AttributeToken), typeof(AndAttributesToken), typeof(EndAttributesToken) }));
            Assert.That(
                TokenizationRuleRegistry.GetSupportedTokenTypes(LexerMode.PipelessText),
                Is.EqualTo(new[]
                {
                    typeof(TextToken),
                    typeof(NewlineToken),
                    typeof(InterpolatedCodeToken),
                    typeof(StartPugInterpolationToken),
                    typeof(EndPipelessTextToken)
                }));
            Assert.That(
                TokenizationRuleRegistry.GetSupportedTokenTypes(LexerMode.PugInterpolation),
                Is.EqualTo(new[] { typeof(EndPugInterpolationToken) }));
        }

        [Test]
        public static void TryTokenizeNext_ShouldLeaveStateWhenCurrentModeRejectsInput()
        {
            LexerMode mode = LexerMode.PugInterpolation;
            SourceReader source = new(new StringReader("class=\"value\""));

            Assert.That(TokenizationRuleRegistry.TryTokenizeNext(ref mode, source, out Token? token), Is.False);
            Assert.That(token, Is.Null);
            Assert.That(mode, Is.EqualTo(LexerMode.PugInterpolation));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(source.Read(0, 5), Is.EqualTo("class"));
        }

        [Test]
        public static void TryTokenizeNext_ShouldCommit()
        {
            LexerMode mode = LexerMode.Default;
            SourceReader source = new(new StringReader(":  strong"));

            Assert.That(TokenizationRuleRegistry.TryTokenizeNext(ref mode, source, out Token? token), Is.True);
            Assert.That(
                token,
                Is.EqualTo(new ColonToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 4)
                }));
            Assert.That(mode, Is.EqualTo(LexerMode.Default));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 4)));
            Assert.That(source.Read(0, 6), Is.EqualTo("strong"));
        }
    }
}
