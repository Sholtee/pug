/********************************************************************************
* TokenizationRuleRegistry.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;

namespace Pug.Internals
{
    /// <summary>
    /// Maps lexer modes and token types to token extraction rules.
    /// </summary>
    internal static class TokenizationRuleRegistry
    {
        #region Private
        private static readonly Dictionary<LexerMode, List<Registration>> RegistrationsByMode = [];

        static TokenizationRuleRegistry()
        {
            Register<ColonToken>(LexerMode.Default, ColonToken.TryTokenize);
            Register<AndAttributesToken>(LexerMode.Default, AndAttributesToken.TryTokenize);
            Register<BlockToken>(LexerMode.Default, BlockToken.TryTokenize);
            Register<BlockCodeToken>(LexerMode.Default, BlockCodeToken.TryTokenize);
            Register<CallToken>(LexerMode.Default, CallToken.TryTokenize);
            Register<MixinToken>(LexerMode.Default, MixinToken.TryTokenize);
            Register<CaseToken>(LexerMode.Default, CaseToken.TryTokenize);
            Register<ClassToken>(LexerMode.Default, ClassToken.TryTokenize);
            Register<CodeToken>(LexerMode.Default, CodeToken.TryTokenize);
            Register<CodeStatementToken>(LexerMode.Default, CodeStatementToken.TryTokenize);
            Register<CommentToken>(LexerMode.Default, CommentToken.TryTokenize);
            Register<DefaultToken>(LexerMode.Default, DefaultToken.TryTokenize);
            Register<DoctypeToken>(LexerMode.Default, DoctypeToken.TryTokenize);
            Register<DotToken>(LexerMode.Default, DotToken.TryTokenize);
            Register<EachToken>(LexerMode.Default, EachToken.TryTokenize);
            Register<EachOfToken>(LexerMode.Default, EachOfToken.TryTokenize);
            Register<ElseIfToken>(LexerMode.Default, ElseIfToken.TryTokenize);
            Register<ElseToken>(LexerMode.Default, ElseToken.TryTokenize);
            Register<EosToken>(LexerMode.Default, EosToken.TryTokenize);
            Register<ExtendsToken>(LexerMode.Default, ExtendsToken.TryTokenize);
            Register<FilterToken>(LexerMode.Default, FilterToken.TryTokenize);
            Register<IdToken>(LexerMode.Default, IdToken.TryTokenize);
            Register<IfToken>(LexerMode.Default, IfToken.TryTokenize);
            Register<IncludeToken>(LexerMode.Default, IncludeToken.TryTokenize);
            Register<IndentToken>(LexerMode.Default, IndentToken.TryTokenize);
            Register<InterpolatedCodeToken>(LexerMode.Default, InterpolatedCodeToken.TryTokenize);
            Register<InterpolationToken>(LexerMode.Default, InterpolationToken.TryTokenize);
            Register<MixinBlockToken>(LexerMode.Default, MixinBlockToken.TryTokenize);
            Register<NewlineToken>(LexerMode.Default, NewlineToken.TryTokenize);
            Register<OutdentToken>(LexerMode.Default, OutdentToken.TryTokenize);
            Register<PathToken>(LexerMode.Default, PathToken.TryTokenize);
            Register<SlashToken>(LexerMode.Default, SlashToken.TryTokenize);
            Register<StartAttributesToken>(LexerMode.Default, StartAttributesToken.TryTokenize, LexerMode.Attributes);
            Register<StartPipelessTextToken>(LexerMode.Default, StartPipelessTextToken.TryTokenize, LexerMode.PipelessText);
            Register<StartPugInterpolationToken>(LexerMode.Default, StartPugInterpolationToken.TryTokenize, LexerMode.PugInterpolation);
            Register<TagToken>(LexerMode.Default, TagToken.TryTokenize);
            Register<TextHtmlToken>(LexerMode.Default, TextHtmlToken.TryTokenize);
            Register<TextToken>(LexerMode.Default, TextToken.TryTokenize);
            Register<WhenToken>(LexerMode.Default, WhenToken.TryTokenize);
            Register<WhileToken>(LexerMode.Default, WhileToken.TryTokenize);
            Register<YieldToken>(LexerMode.Default, YieldToken.TryTokenize);

            Register<AttributeToken>(LexerMode.Attributes, AttributeToken.TryTokenize);
            Register<AndAttributesToken>(LexerMode.Attributes, AndAttributesToken.TryTokenize);
            Register<EndAttributesToken>(LexerMode.Attributes, EndAttributesToken.TryTokenize, LexerMode.Default);

            Register<TextToken>(LexerMode.PipelessText, TextToken.TryTokenize);
            Register<NewlineToken>(LexerMode.PipelessText, NewlineToken.TryTokenize);
            Register<InterpolatedCodeToken>(LexerMode.PipelessText, InterpolatedCodeToken.TryTokenize);
            Register<StartPugInterpolationToken>(LexerMode.PipelessText, StartPugInterpolationToken.TryTokenize, LexerMode.PugInterpolation);
            Register<EndPipelessTextToken>(LexerMode.PipelessText, EndPipelessTextToken.TryTokenize, LexerMode.Default);

            Register<EndPugInterpolationToken>(LexerMode.PugInterpolation, EndPugInterpolationToken.TryTokenize, LexerMode.Default);
        }

        private static void Register<TToken>(LexerMode mode, TryTokenizeToken tryTokenizeToken, LexerMode? nextMode = null) where TToken : Token
        {
            if (!RegistrationsByMode.TryGetValue(mode, out List<Registration>? registrations))
            {
                registrations = [];
                RegistrationsByMode.Add(mode, registrations);
            }

            registrations.Add
            (
                new Registration(typeof(TToken), tryTokenizeToken, nextMode)
            );
        }

        private delegate bool TryTokenizeToken(Stream source, ref Location location, out Token? token);

        private sealed class Registration(Type tokenType, TryTokenizeToken tryTokenize, LexerMode? nextMode)
        {
            public Type TokenType { get; } = tokenType;

            public LexerMode? NextMode { get; } = nextMode;

            public bool TryTokenize(Stream source, ref Location location, out Token? token)
            {
                long originalPosition = source.Position;
                Location originalLocation = location;

                if (tryTokenize(source, ref location, out token))
                    return true;

                source.Position = originalPosition;
                location = originalLocation;
                token = null;

                return false;
            }
        }
        #endregion

        /// <summary>
        /// Gets the token types supported in the supplied lexer mode in extraction order.
        /// </summary>
        /// <param name="mode">The lexer mode to inspect.</param>
        /// <returns>The supported token types.</returns>
        public static IReadOnlyList<Type> GetSupportedTokenTypes(LexerMode mode)
        {
            if (!RegistrationsByMode.TryGetValue(mode, out List<Registration>? registrations))
                return Array.Empty<Type>();

            Type[] tokenTypes = new Type[registrations.Count];

            for (int i = 0; i < registrations.Count; i++)
                tokenTypes[i] = registrations[i].TokenType;

            return tokenTypes;
        }

        /// <summary>
        /// Attempts to extract the next token by trying the mode's registered rules in priority order.
        /// </summary>
        /// <param name="mode">The current lexer mode. Updated when the matching rule declares a mode transition.</param>
        /// <param name="source">The source stream being tokenized.</param>
        /// <param name="location">The one-based source location.</param>
        /// <param name="token">The extracted token, when a rule matches.</param>
        /// <returns><see langword="true" /> when a token was extracted.</returns>
        public static bool TryTokenizeNext(ref LexerMode mode, Stream source, ref Location location, out Token? token)
        {
            if (RegistrationsByMode.TryGetValue(mode, out List<Registration>? registrations))
            {
                foreach (Registration candidate in registrations)
                {
                    Location candidateLocation = location;

                    if (candidate.TryTokenize(source, ref candidateLocation, out token))
                    {
                        location = candidateLocation;
                        mode = candidate.NextMode ?? mode;

                        return true;
                    }
                }
            }

            token = null;
            return false;
        }
    }
}
