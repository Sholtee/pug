/********************************************************************************
* Tokenizer.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Pug.Internals
{
    using Properties;

    using TryTokenizeToken = Func<LexerState, TokenizationResult>;

    /// <summary>
    /// Maps lexer modes and token types to token extraction rules.
    /// </summary>
    internal static class Tokenizer
    {
        #region Private
        private static readonly Dictionary<LexerMode, List<Registration>> s_registrations = [];

        static Tokenizer()
        {
            Register<EosToken>(LexerMode.Default);
            // Register default layout as one tokenizer so the line indentation is read once,
            // while diagnostics still list the emitted layout token names.
            Register<LayoutToken>(LexerMode.Default, LexerMode.Default, typeof(IndentToken).Name, typeof(NewlineToken).Name, typeof(OutdentToken).Name);

            RegisterStatementTokens(LexerMode.Default);
            RegisterStatementTokens(LexerMode.Statement);

            Register<ColonToken>(LexerMode.Tag, LexerMode.Default);
            Register<AndAttributesToken>(LexerMode.Tag);
            Register<ClassToken>(LexerMode.Tag);
            Register<CodeToken>(LexerMode.Tag);
            Register<DotToken>(LexerMode.Tag);
            Register<EosToken>(LexerMode.Tag, LexerMode.Default);
            Register<IdToken>(LexerMode.Tag);
            Register<TextInterpolationToken>(LexerMode.Tag);
            Register<NewlineToken>(LexerMode.Tag, LexerMode.Default);
            Register<SlashToken>(LexerMode.Tag);
            Register<StartAttributesToken>(LexerMode.Tag, LexerMode.Attributes);
            Register<StartPipelessTextToken>(LexerMode.Tag, LexerMode.PipelessText);
            Register<StartPugInterpolationToken>(LexerMode.Tag, LexerMode.PugInterpolation);
            Register<StartTextToken>(LexerMode.Tag, LexerMode.Text, typeof(TextToken).Name);

            Register<PathToken>(LexerMode.Path, LexerMode.Default);
            Register<EosToken>(LexerMode.Path, LexerMode.Default);
            Register<NewlineToken>(LexerMode.Path, LexerMode.Default);

            Register<AttributeToken>(LexerMode.Attributes);
            Register<AndAttributesToken>(LexerMode.Attributes);
            Register<EndAttributesToken>(LexerMode.Attributes, LexerMode.Tag);

            // PipeText is a one-step text-start mode: it may consume the optional
            // space after "|" without emitting a token, then moves to Text so
            // later spaces, such as those after interpolation, stay real text.
            Register<EosToken>(LexerMode.PipeText, LexerMode.Default);
            Register<NewlineToken>(LexerMode.PipeText, LexerMode.Default);
            Register<StartTextToken>(LexerMode.PipeText, LexerMode.Text, typeof(TextToken).Name);
            Register<TextInterpolationToken>(LexerMode.PipeText, LexerMode.Text);
            Register<TextToken>(LexerMode.PipeText, LexerMode.Text);

            // Text is the steady-state text body. It intentionally does not use
            // StartTextToken because leading spaces here are text content.
            Register<EosToken>(LexerMode.Text, LexerMode.Default);
            Register<NewlineToken>(LexerMode.Text, LexerMode.Default);
            Register<TextInterpolationToken>(LexerMode.Text);
            Register<TextToken>(LexerMode.Text);

            Register<TextToken>(LexerMode.PipelessText);
            Register<NewlineToken>(LexerMode.PipelessText);
            Register<TextInterpolationToken>(LexerMode.PipelessText);
            Register<StartPugInterpolationToken>(LexerMode.PipelessText, LexerMode.PipelessTextPugInterpolation);
            Register<EndPipelessTextToken>(LexerMode.PipelessText, LexerMode.Default);

            Register<EndPugInterpolationToken>(LexerMode.PugInterpolation, LexerMode.Tag);

            Register<EndPugInterpolationToken>(LexerMode.PipelessTextPugInterpolation, LexerMode.PipelessText);

            static void RegisterStatementTokens(LexerMode mode)
            {
                Register<BlockToken>(mode, LexerMode.Default);
                Register<BlockCodeToken>(mode, LexerMode.Default);
                Register<CallToken>(mode, LexerMode.Default);
                Register<MixinToken>(mode, LexerMode.Default);
                Register<CaseToken>(mode, LexerMode.Default);
                Register<ClassToken>(mode, LexerMode.Tag);
                Register<CodeToken>(mode, LexerMode.Default);
                Register<CodeStatementToken>(mode, LexerMode.Default);
                Register<CommentToken>(mode, LexerMode.Default);
                Register<DefaultToken>(mode, LexerMode.Default);
                Register<DoctypeToken>(mode, LexerMode.Default);
                Register<EachToken>(mode, LexerMode.Default);
                Register<ElseIfToken>(mode, LexerMode.Default);
                Register<ElseToken>(mode, LexerMode.Default);
                Register<ExtendsToken>(mode, LexerMode.Path);
                Register<FilterToken>(mode, LexerMode.Default);
                Register<IdToken>(mode, LexerMode.Tag);
                Register<IfToken>(mode, LexerMode.Default);
                Register<IncludeToken>(mode, LexerMode.Path);
                Register<DynamicTagToken>(mode, LexerMode.Tag);
                Register<MixinBlockToken>(mode, LexerMode.Default);
                Register<TagToken>(mode, LexerMode.Tag);
                Register<TextHtmlToken>(mode, LexerMode.Default);
                Register<PipeToken>(mode, LexerMode.PipeText);
                Register<YieldToken>(mode, LexerMode.Default);
                Register<WhenToken>(mode, LexerMode.Default);
                Register<WhileToken>(mode, LexerMode.Default);
                Register<StartTextToken>(mode, LexerMode.Text, typeof(TextToken).Name);
            }
        }

        [OverloadResolutionPriority(1)]
        private static void Register<TToken>(LexerMode mode, LexerMode? nextMode = null) where TToken : Token => Register<TToken>(mode, nextMode ?? mode, typeof(TToken).Name);

        [OverloadResolutionPriority(0)]
        private static void Register<TToken>(LexerMode mode, LexerMode nextMode, params string[] expectedTokenNames) where TToken : Token
        {
            TryTokenizeToken tokenizer = (TryTokenizeToken) typeof(TToken)
                .GetMethod
                (
                    "TryTokenize",
                    BindingFlags.Public | BindingFlags.Static,
                    binder: null,
                    types: [typeof(LexerState)],
                    modifiers: null
                )!
                .CreateDelegate(typeof(TryTokenizeToken));

            if (!s_registrations.TryGetValue(mode, out List<Registration>? registrations))
            {
                registrations = [];
                s_registrations.Add(mode, registrations);
            }

            registrations.Add
            (
                new Registration(tokenizer, nextMode, expectedTokenNames)
            );
        }

        private sealed record Registration(TryTokenizeToken TryTokenize, LexerMode NextMode, IReadOnlyList<string> ExpectedTokenNames);
        #endregion

        /// <summary>
        /// Extracts tokens from the supplied source.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="mode">The lexer mode where tokenization starts.</param>
        /// <returns>The extracted tokens.</returns>
        public static IEnumerable<Token> TryTokenize(SourceReader source, LexerMode mode = LexerMode.Default)
        {
            LexerState state = new(source);

            while (!source.EndOfSource || source.RetainedLength > 0)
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
                    throw new InvalidOperationException
                    (
                        string.Format
                        (
                            Resources.Culture,
                            Resources.Lexer_TokenizationFailed,
                            string.Join(", ", registrations?.SelectMany(static r => r.ExpectedTokenNames) ?? [])
                        )
                    );
            }
        }
    }
}
