/********************************************************************************
* Tokenizer.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Maps lexer modes and token types to token extraction rules.
    /// </summary>
    internal static class Tokenizer
    {
        #region Private
        private static readonly Dictionary<LexerMode, List<Registration>> s_registrations = [];

        static Tokenizer()
        {
            Register<EosToken>(TokenKind.Eos, LexerMode.Default, EosToken.TryTokenize);
            Register<IndentToken>(TokenKind.Indent, LexerMode.Default, IndentToken.TryTokenize);
            Register<NewlineToken>(TokenKind.Newline, LexerMode.Default, NewlineToken.TryTokenize);
            Register<OutdentToken>(TokenKind.Outdent, LexerMode.Default, OutdentToken.TryTokenize);

            Register<BlockToken>(TokenKind.Block, LexerMode.Statement, BlockToken.TryTokenize, LexerMode.Default);
            Register<BlockCodeToken>(TokenKind.BlockCode, LexerMode.Statement, BlockCodeToken.TryTokenize, LexerMode.Default);
            Register<CallToken>(TokenKind.Call, LexerMode.Statement, CallToken.TryTokenize, LexerMode.Default);
            Register<MixinToken>(TokenKind.Mixin, LexerMode.Statement, MixinToken.TryTokenize, LexerMode.Default);
            Register<CaseToken>(TokenKind.Case, LexerMode.Statement, CaseToken.TryTokenize, LexerMode.Default);
            Register<ClassToken>(TokenKind.Class, LexerMode.Statement, ClassToken.TryTokenize, LexerMode.Tag);
            Register<CodeToken>(TokenKind.Code, LexerMode.Statement, CodeToken.TryTokenize, LexerMode.Default);
            Register<CodeStatementToken>(TokenKind.CodeStatement, LexerMode.Statement, CodeStatementToken.TryTokenize, LexerMode.Default);
            Register<CommentToken>(TokenKind.Comment, LexerMode.Statement, CommentToken.TryTokenize, LexerMode.Default);
            Register<DefaultToken>(TokenKind.Default, LexerMode.Statement, DefaultToken.TryTokenize, LexerMode.Default);
            Register<DoctypeToken>(TokenKind.Doctype, LexerMode.Statement, DoctypeToken.TryTokenize, LexerMode.Default);
            Register<EachToken>(TokenKind.Each, LexerMode.Statement, EachToken.TryTokenize, LexerMode.Default);
            Register<EachOfToken>(TokenKind.EachOf, LexerMode.Statement, EachOfToken.TryTokenize, LexerMode.Default);
            Register<ElseIfToken>(TokenKind.ElseIf, LexerMode.Statement, ElseIfToken.TryTokenize, LexerMode.Default);
            Register<ElseToken>(TokenKind.Else, LexerMode.Statement, ElseToken.TryTokenize, LexerMode.Default);
            Register<ExtendsToken>(TokenKind.Extends, LexerMode.Statement, ExtendsToken.TryTokenize, LexerMode.Path);
            Register<FilterToken>(TokenKind.Filter, LexerMode.Statement, FilterToken.TryTokenize, LexerMode.Default);
            Register<IdToken>(TokenKind.Id, LexerMode.Statement, IdToken.TryTokenize, LexerMode.Tag);
            Register<IfToken>(TokenKind.If, LexerMode.Statement, IfToken.TryTokenize, LexerMode.Default);
            Register<IncludeToken>(TokenKind.Include, LexerMode.Statement, IncludeToken.TryTokenize, LexerMode.Path);
            Register<InterpolationToken>(TokenKind.Interpolation, LexerMode.Statement, InterpolationToken.TryTokenize, LexerMode.Tag);
            Register<MixinBlockToken>(TokenKind.MixinBlock, LexerMode.Statement, MixinBlockToken.TryTokenize, LexerMode.Default);
            Register<TagToken>(TokenKind.Tag, LexerMode.Statement, TagToken.TryTokenize, LexerMode.Tag);
            Register<TextHtmlToken>(TokenKind.TextHtml, LexerMode.Statement, TextHtmlToken.TryTokenize, LexerMode.Default);
            Register<TextToken>(TokenKind.Text, LexerMode.Statement, TextToken.TryTokenize, LexerMode.Default);
            Register<WhenToken>(TokenKind.When, LexerMode.Statement, WhenToken.TryTokenize, LexerMode.Default);
            Register<WhileToken>(TokenKind.While, LexerMode.Statement, WhileToken.TryTokenize, LexerMode.Default);
            Register<YieldToken>(TokenKind.Yield, LexerMode.Statement, YieldToken.TryTokenize, LexerMode.Default);

            Register<ColonToken>(TokenKind.Colon, LexerMode.Tag, ColonToken.TryTokenize, LexerMode.Default);
            Register<AndAttributesToken>(TokenKind.AndAttributes, LexerMode.Tag, AndAttributesToken.TryTokenize);
            Register<ClassToken>(TokenKind.Class, LexerMode.Tag, ClassToken.TryTokenize);
            Register<CodeToken>(TokenKind.Code, LexerMode.Tag, CodeToken.TryTokenize);
            Register<DotToken>(TokenKind.Dot, LexerMode.Tag, DotToken.TryTokenize);
            Register<EosToken>(TokenKind.Eos, LexerMode.Tag, EosToken.TryTokenize, LexerMode.Default);
            Register<IdToken>(TokenKind.Id, LexerMode.Tag, IdToken.TryTokenize);
            Register<InterpolatedCodeToken>(TokenKind.InterpolatedCode, LexerMode.Tag, InterpolatedCodeToken.TryTokenize);
            Register<NewlineToken>(TokenKind.Newline, LexerMode.Tag, NewlineToken.TryTokenize, LexerMode.Default);
            Register<SlashToken>(TokenKind.Slash, LexerMode.Tag, SlashToken.TryTokenize);
            Register<StartAttributesToken>(TokenKind.StartAttributes, LexerMode.Tag, StartAttributesToken.TryTokenize, LexerMode.Attributes);
            Register<StartPipelessTextToken>(TokenKind.StartPipelessText, LexerMode.Tag, StartPipelessTextToken.TryTokenize, LexerMode.PipelessText);
            Register<StartPugInterpolationToken>(TokenKind.StartPugInterpolation, LexerMode.Tag, StartPugInterpolationToken.TryTokenize, LexerMode.PugInterpolation);
            Register<TextToken>(TokenKind.Text, LexerMode.Tag, TextToken.TryTokenize);

            Register<PathToken>(TokenKind.Path, LexerMode.Path, PathToken.TryTokenize, LexerMode.Default);
            Register<EosToken>(TokenKind.Eos, LexerMode.Path, EosToken.TryTokenize, LexerMode.Default);
            Register<NewlineToken>(TokenKind.Newline, LexerMode.Path, NewlineToken.TryTokenize, LexerMode.Default);

            Register<AttributeToken>(TokenKind.Attribute, LexerMode.Attributes, AttributeToken.TryTokenize);
            Register<AndAttributesToken>(TokenKind.AndAttributes, LexerMode.Attributes, AndAttributesToken.TryTokenize);
            Register<EndAttributesToken>(TokenKind.EndAttributes, LexerMode.Attributes, EndAttributesToken.TryTokenize, LexerMode.Tag);

            Register<TextToken>(TokenKind.Text, LexerMode.PipelessText, TextToken.TryTokenize);
            Register<NewlineToken>(TokenKind.Newline, LexerMode.PipelessText, NewlineToken.TryTokenize);
            Register<InterpolatedCodeToken>(TokenKind.InterpolatedCode, LexerMode.PipelessText, InterpolatedCodeToken.TryTokenize);
            Register<StartPugInterpolationToken>(TokenKind.StartPugInterpolation, LexerMode.PipelessText, StartPugInterpolationToken.TryTokenize, LexerMode.PipelessTextPugInterpolation);
            Register<EndPipelessTextToken>(TokenKind.EndPipelessText, LexerMode.PipelessText, EndPipelessTextToken.TryTokenize, LexerMode.Default);

            Register<EndPugInterpolationToken>(TokenKind.EndPugInterpolation, LexerMode.PugInterpolation, EndPugInterpolationToken.TryTokenize, LexerMode.Tag);

            Register<EndPugInterpolationToken>(TokenKind.EndPugInterpolation, LexerMode.PipelessTextPugInterpolation, EndPugInterpolationToken.TryTokenize, LexerMode.PipelessText);
        }

        private static void Register<TToken>(TokenKind tokenKind, LexerMode mode, TryTokenizeToken tryTokenizeToken, LexerMode? nextMode = null) where TToken : Token
        {
            if (!s_registrations.TryGetValue(mode, out List<Registration>? registrations))
            {
                registrations = [];
                s_registrations.Add(mode, registrations);
            }

            registrations.Add
            (
                new Registration(tokenKind, typeof(TToken), tryTokenizeToken, nextMode ?? mode)
            );
        }

        private delegate TokenizationResult TryTokenizeToken(LexerState state);

        private sealed record Registration(TokenKind TokenKind, Type TokenType, TryTokenizeToken TryTokenize, LexerMode NextMode);
        #endregion

        /// <summary>
        /// Gets the token types registered directly for the supplied lexer mode in extraction order.
        /// </summary>
        /// <param name="mode">The lexer mode to inspect.</param>
        /// <returns>The directly registered token types.</returns>
        public static IReadOnlyList<Type> GetSupportedTokenTypes(LexerMode mode)
        {
            List<Type> result = [];

            if (s_registrations.TryGetValue(mode, out List<Registration>? registrations))
            {
                foreach (Registration registration in registrations)
                {
                    result.Add(registration.TokenType);
                }
            }

            return result;
        }

        /// <summary>
        /// Extracts tokens from the supplied source.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="mode">The lexer mode where tokenization starts.</param>
        /// <returns>The extracted tokens.</returns>
        public static IEnumerable<Token> TryTokenize(SourceReader source, LexerMode mode = LexerMode.Default)
        {
            LexerState state = new(source);

            while (!source.EndOfSource)
            {
                bool matched = false;

                if (s_registrations.TryGetValue(mode, out List<Registration>? registrations))
                    foreach (Registration registration in registrations)
                        if (registration.TryTokenize(state) is TokenizationSuccess success)
                        {
                            foreach (Token token in success.Tokens)
                                yield return token;

                            mode = registration.NextMode;
                            matched = true;
                            break;
                        }

                if (!matched)
                {
                    if (mode == LexerMode.Default)
                    {
                        // Default scans source structure first. If no structural token matches,
                        // a statement may still start at the same source position.
                        mode = LexerMode.Statement;
                        continue;
                    }

                    throw new InvalidOperationException($"Failed to tokenize. Supported token types: {string.Join(", ", GetExpectedTokens(mode))}");
                }
            }

            static IReadOnlyList<TokenKind> GetExpectedTokens(LexerMode mode)
            {
                List<TokenKind> result = [];

                if (s_registrations.TryGetValue(mode, out List<Registration>? registrations))
                {
                    foreach (Registration registration in registrations)
                        result.Add(registration.TokenKind);

                    if (mode == LexerMode.Default)
                        result.AddRange
                        (
                            GetExpectedTokens(LexerMode.Statement)
                        );
                }

                return result;
            }
        }
    }
}
