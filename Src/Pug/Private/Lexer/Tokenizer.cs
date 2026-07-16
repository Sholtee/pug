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
    /// Defines token registration sets and extracts tokens from source text.
    /// </summary>
    internal static class Tokenizer
    {
        #region Private
        static Tokenizer()
        {
            RegistrationSet
                defaultMode = new(),
                statementMode = new(),
                tagMode = new(),
                attributesMode = new(),
                filterMode = new(),
                filterAttributesMode = new(),
                textMode = new(),
                startPipelessTextMode = new(),
                pipelessTextMode = new(),

                // Line-end handling accepts only layout or the physical end of the source.
                // Both continue with the default registrations.
                lineEnd = new RegistrationSet()
                    .Register<EosToken>(defaultMode)
                    .Register<LayoutToken>(defaultMode, LayoutToken.ExpectedTokenNames);

            // Default registrations include line-end handling so layout can be
            // consumed before the next statement.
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
                .Register<DotToken>(startPipelessTextMode);

            attributesMode
                .Register<AttributeToken>(attributesMode)
                .Register<EndAttributesToken>(tagMode);

            // These are the steady-state registrations for inline text. They intentionally
            // omit StartTextToken because leading spaces here are text content.
            textMode
                .Include(lineEnd)
                .Register<TextInterpolationToken>(textMode)
                .Register<TextToken>(textMode);

            startPipelessTextMode
                .Register<StartPipelessTextToken>(pipelessTextMode, [typeof(PipelessTextToken).Name])
                .Include(lineEnd);

            pipelessTextMode
                .Register<TextInterpolationToken>(pipelessTextMode)
                .Register<PipelessTextToken>(pipelessTextMode)
                .Include(lineEnd);

            filterMode
                .Register<StartAttributesToken>(filterAttributesMode)
                .Include(startPipelessTextMode);

            filterAttributesMode
                .Register<AttributeToken>(filterAttributesMode)
                .Register<EndAttributesToken>(startPipelessTextMode);

            Default = defaultMode;
            Statement = statementMode;
            Tag = tagMode;
            Attributes = attributesMode;
            Text = textMode;
            PipelessText = startPipelessTextMode;
            LineEnd = lineEnd;

            void RegisterStatementTokens(RegistrationSet registrations)
            {
                registrations
                    .Register<BlockToken>(lineEnd)
                    .Register<UnbufferedCodeToken>(lineEnd)
                    .Register<CallToken>(lineEnd)
                    .Register<MixinToken>(lineEnd)
                    .Register<CaseToken>(lineEnd)
                    .Register<ClassToken>(tagMode)
                    .Register<RenderedExpressionToken>(lineEnd)
                    .Register<CommentToken>(lineEnd)
                    .Register<DefaultToken>(lineEnd)
                    .Register<DoctypeToken>(lineEnd)
                    .Register<EachToken>(lineEnd)
                    .Register<ElseIfToken>(lineEnd)
                    .Register<ElseToken>(lineEnd)
                    .Register<ExtendsToken>(lineEnd)
                    .Register<FilterToken>(filterMode)
                    .Register<IdToken>(tagMode)
                    .Register<IfToken>(lineEnd)
                    .Register<IncludeToken>(lineEnd)
                    .Register<DynamicTagToken>(tagMode)
                    .Register<MixinBlockToken>(lineEnd)
                    .Register<WhileToken>(lineEnd)
                    .Register<YieldToken>(lineEnd)
                    .Register<WhenToken>(lineEnd)
                    .Register<TagToken>(tagMode)
                    .Register<PipeToken>(textMode)
                    .Register<StartTextToken>(textMode, [typeof(TextToken).Name]);
            }
        }
        #endregion

        /// <summary>
        /// Gets the registrations used at the beginning of a source or after layout.
        /// </summary>
        public static ITokenizer Default { get; }

        /// <summary>
        /// Gets the registrations used at the beginning of a statement.
        /// </summary>
        public static ITokenizer Statement { get; }

        /// <summary>
        /// Gets the registrations allowed after a tag match.
        /// </summary>
        public static ITokenizer Tag { get; }

        /// <summary>
        /// Gets the registrations used inside an attribute list.
        /// </summary>
        public static ITokenizer Attributes { get; }

        /// <summary>
        /// Gets the registrations used inside inline text.
        /// </summary>
        public static ITokenizer Text { get; }

        /// <summary>
        /// Gets the registrations used to enter a pipeless text block.
        /// </summary>
        public static ITokenizer PipelessText { get; }

        /// <summary>
        /// Gets the registrations allowed after a completed line.
        /// </summary>
        public static ITokenizer LineEnd { get; }

        /// <summary>
        /// Extracts tokens from the supplied source using <see cref="Default"/> registrations.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <returns>The extracted tokens.</returns>
        public static IEnumerable<Token> TryTokenize(SourceReader source) => TryTokenize(source, Default);

        /// <summary>
        /// Extracts tokens from the supplied source using the specified registrations.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="tokenizer">The tokenizer to use.</param>
        /// <returns>The extracted tokens.</returns>
        public static IEnumerable<Token> TryTokenize(SourceReader source, ITokenizer tokenizer)
        {
            LexerState state = new(source);
            List<Token> tokens = [];

            while (!source.EndOfSource || source.RetainedLength > 0)
            {
                tokens.Clear();

                if (!tokenizer.TryTokenize(state, tokens, out ITokenizer nextTokenizer))
                {
                    throw new InvalidOperationException
                    (
                        string.Format
                        (
                            Resources.Culture,
                            Resources.Lexer_TokenizationFailed,
                            string.Join(", ", tokenizer.ExpectedTokenNames)
                        )
                    );
                }

                for (int index = 0; index < tokens.Count; index++)
                    yield return tokens[index];

                tokenizer = nextTokenizer;
            }
        }
    }
}
