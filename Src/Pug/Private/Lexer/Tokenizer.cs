/********************************************************************************
* Tokenizer.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics;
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
                mixinCallMode = new(),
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

            // Mixin calls retain tag content continuations, but intentionally
            // exclude every form of tag attribute registration.
            mixinCallMode
                .Include(lineEnd)
                .Register<ColonToken>(defaultMode)
                .Register<RenderedExpressionToken>(lineEnd)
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

            Default = defaultMode;
            Statement = statementMode;
            Tag = tagMode;
            MixinCall = mixinCallMode;
            Attributes = attributesMode;
            Text = textMode;
            PipelessText = pipelessTextMode;
            LineEnd = lineEnd;

            void RegisterStatementTokens(RegistrationSet registrations)
            {
                registrations
                    .Register<BlockToken>(lineEnd)
                    .Register<UnbufferedCodeToken>(lineEnd)
                    .Register<CallToken>(mixinCallMode)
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
                    .Register<FilterToken>(lineEnd)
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
        public static IRegistrationSet Default { get; }

        /// <summary>
        /// Gets the registrations used at the beginning of a statement.
        /// </summary>
        public static IRegistrationSet Statement { get; }

        /// <summary>
        /// Gets the registrations allowed after a tag match.
        /// </summary>
        public static IRegistrationSet Tag { get; }

        /// <summary>
        /// Gets the non-attribute registrations allowed after a mixin call.
        /// </summary>
        public static IRegistrationSet MixinCall { get; }

        /// <summary>
        /// Gets the registrations used inside an attribute list.
        /// </summary>
        public static IRegistrationSet Attributes { get; }

        /// <summary>
        /// Gets the registrations used inside inline text.
        /// </summary>
        public static IRegistrationSet Text { get; }

        /// <summary>
        /// Gets the registrations used inside a pipeless text block.
        /// </summary>
        public static IRegistrationSet PipelessText { get; }

        /// <summary>
        /// Gets the registrations allowed after a completed line.
        /// </summary>
        public static IRegistrationSet LineEnd { get; }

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
        /// <param name="registrations">The registrations where tokenization starts.</param>
        /// <returns>The extracted tokens.</returns>
        public static IEnumerable<Token> TryTokenize(SourceReader source, IRegistrationSet registrations)
        {
            LexerState state = new(source);

            while (!source.EndOfSource || source.RetainedLength > 0)
            {
                switch (registrations.TryTokenize(state))
                {
                    case TokenizationFailure failure:
                        throw new InvalidOperationException
                        (
                            string.Format
                            (
                                Resources.Culture,
                                Resources.Lexer_TokenizationFailed,
                                string.Join(", ", failure.ExpectedTokenNames)
                            )
                        );

                    case TokenizationSuccess success:
                        foreach (Token token in success.Tokens)
                            yield return token;

                        registrations = success.Next!;
                        break;

                    default:
                        Debug.Fail($"Unknown {nameof(TokenizationResult)}");
                        yield break;
                }
            }
        }
    }
}
