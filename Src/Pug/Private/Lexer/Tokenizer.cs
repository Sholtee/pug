/********************************************************************************
* Tokenizer.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Maps lexer modes and token types to token extraction rules.
    /// </summary>
    internal static class Tokenizer
    {
        #region Private
        private static readonly Dictionary<LexerMode, RegistrationSet> s_registrations = [];

        static Tokenizer()
        {
            RegistrationSet
                defaultMode = new(),
                statementMode = new(),
                tagMode = new(),
                attributesMode = new(),
                textMode = new(),
                pipelessTextMode = new(),

                // A completed line may only reach source layout or the physical end
                // of the source. Both transition back to the regular statement mode.
                lineEnd = new RegistrationSet()
                    .Register<EosToken>(defaultMode)
                    .Register<LayoutToken>(defaultMode, LayoutToken.ExpectedTokenNames);

            // Default mode may encounter layout before the next statement.
            defaultMode.Include(lineEnd);

            RegisterStatementTokens(defaultMode);
            RegisterStatementTokens(statementMode);

            tagMode
                .Include(lineEnd)
                .Register<ColonToken>(defaultMode)
                .Register<AndAttributesToken>(tagMode)
                .Register<ClassToken>(tagMode)
                .Register<RenderedExpressionToken>(lineEnd)
                .Register<IdToken>(tagMode)
                .Register<SlashToken>(lineEnd)
                .Register<StartAttributesToken>(attributesMode)
                .Register<StartTextToken>(textMode, [typeof(TextToken).Name])
                .Register<DotToken>(pipelessTextMode);

            attributesMode
                .Register<AttributeToken>(attributesMode)
                .Register<EndAttributesToken>(tagMode);

            // Text is the steady-state text body. It intentionally does not use
            // StartTextToken because leading spaces here are text content.
            textMode
                .Include(lineEnd)
                .Register<TextInterpolationToken>(textMode)
                .Register<TextToken>(textMode);

            pipelessTextMode
                .Register<TextInterpolationToken>(pipelessTextMode)
                .Register<PipelessTextToken>(pipelessTextMode)
                .Include(lineEnd);

            s_registrations.Add(LexerMode.Default, defaultMode);
            s_registrations.Add(LexerMode.Statement, statementMode);
            s_registrations.Add(LexerMode.Tag, tagMode);
            s_registrations.Add(LexerMode.Attributes, attributesMode);
            s_registrations.Add(LexerMode.Text, textMode);
            s_registrations.Add(LexerMode.PipelessText, pipelessTextMode);

            void RegisterStatementTokens(RegistrationSet registrations)
            {
                registrations
                    .Register<BlockToken>(defaultMode)
                    .Register<UnbufferedCodeToken>(defaultMode)
                    // Mixin calls intentionally do not transition directly to Tag
                    // mode, so a parenthesized tag attribute list cannot follow.
                    .Register<CallToken>(defaultMode)
                    .Register<MixinToken>(defaultMode)
                    .Register<CaseToken>(defaultMode)
                    .Register<ClassToken>(tagMode)
                    .Register<RenderedExpressionToken>(lineEnd)
                    .Register<CommentToken>(defaultMode)
                    .Register<DefaultToken>(defaultMode)
                    .Register<DoctypeToken>(defaultMode)
                    .Register<EachToken>(defaultMode)
                    .Register<ElseIfToken>(defaultMode)
                    .Register<ElseToken>(defaultMode)
                    .Register<ExtendsToken>(defaultMode)
                    .Register<FilterToken>(defaultMode)
                    .Register<IdToken>(tagMode)
                    .Register<IfToken>(defaultMode)
                    .Register<IncludeToken>(defaultMode)
                    .Register<DynamicTagToken>(tagMode)
                    .Register<MixinBlockToken>(defaultMode)
                    .Register<WhileToken>(defaultMode)
                    .Register<TagToken>(tagMode)
                    .Register<PipeToken>(textMode)
                    .Register<YieldToken>(defaultMode)
                    .Register<WhenToken>(defaultMode)
                    .Register<StartTextToken>(textMode, [typeof(TextToken).Name]);
            }
        }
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
            s_registrations.TryGetValue(mode, out RegistrationSet? registrations);

            while (!source.EndOfSource || source.RetainedLength > 0)
            {
                if (registrations is null || !registrations.TryTokenize(state, out TokenizationSuccess? success, out RegistrationSet? next))
                    throw new InvalidOperationException
                    (
                        string.Format
                        (
                            Resources.Culture,
                            Resources.Lexer_TokenizationFailed,
                            string.Join(", ", registrations?.ExpectedTokenNames ?? [])
                        )
                    );

                foreach (Token token in success.Tokens)
                    yield return token;

                registrations = next;
            }
        }
    }
}
