/********************************************************************************
* Lexer.cs                                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Defines token registration sets and extracts tokens from source text.
    /// </summary>
    internal static class Lexer
    {
        #region Private
        /// <summary>
        /// Builds the immutable lexer-mode graph.
        /// </summary>
        /// <remarks>
        /// <code>
        /// Preamble:
        ///   Newline | SilentComment | Using     -&gt; Preamble
        ///   Doctype                             -&gt; LineEnd
        ///   otherwise                           -&gt; Default rules
        ///
        /// Default:
        ///   Eos | Layout                        -&gt; Default
        ///   otherwise                           -&gt; Statement rules
        ///
        /// Statement:
        ///   Class | Id | DynamicTag | Tag       -&gt; Tag
        ///   Filter                              -&gt; Filter
        ///   Pipe | StartText                    -&gt; Text
        ///   RenderedComment | SilentComment     -&gt; LineEnd
        ///   otherwise                           -&gt; LineEnd
        ///
        /// Tag:
        ///   Eos | Layout                        -&gt; Default
        ///   Colon                               -&gt; Statement
        ///   AndAttributes | Class | Id          -&gt; Tag
        ///   RenderedExpression | Slash          -&gt; LineEnd
        ///   StartAttributes                     -&gt; Attributes
        ///   StartText                           -&gt; Text
        ///   Dot                                 -&gt; StartPipelessText
        ///
        /// Attributes:
        ///   Attribute                           -&gt; Attributes
        ///   EndAttributes                       -&gt; Tag
        ///
        /// Text:
        ///   TextInterpolation | Text            -&gt; Text
        ///   Eos | Layout                        -&gt; Default
        ///
        /// StartPipelessText:
        ///   StartPipelessText                   -&gt; PipelessText
        ///   Eos | Layout                        -&gt; Default
        ///
        /// PipelessText:
        ///   TextInterpolation | PipelessText    -&gt; PipelessText
        ///   Eos | Layout                        -&gt; Default
        ///
        /// Filter:
        ///   StartAttributes                     -&gt; FilterAttributes
        ///   otherwise                           -&gt; StartPipelessText
        ///
        /// FilterAttributes:
        ///   Attribute                           -&gt; FilterAttributes
        ///   EndAttributes                       -&gt; StartPipelessText
        ///
        /// LineEnd:
        ///   Eos | Layout                        -&gt; Default
        /// </code>
        /// </remarks>
        static Lexer()
        {
            RegistrationSet
                preambleMode = new(),
                defaultMode = new(),
                statementMode = new(),
                tagMode = new(),
                attributesMode = new(),
                filterMode = new(),
                filterAttributesMode = new(),
                textMode = new(),
                startPipelessTextMode = new(),
                pipelessTextMode = new(),
                lineEnd = new();

            // Line-end handling accepts only layout or the physical end of the source.
            // Both continue with the default registrations.
            lineEnd
                .Register<EosToken>(defaultMode)
                .Register<LayoutToken>(defaultMode, LayoutToken.ExpectedTokenNames);

            // Default registrations include line-end handling so layout can be
            // consumed before the next statement.
            defaultMode.Include(lineEnd);

            RegisterStatementTokens(defaultMode);
            RegisterStatementTokens(statementMode);

            // A direct newline registration preserves the preamble only while indentation
            // remains unchanged. Other layout transitions fall through to defaultMode and
            // therefore close the preamble.
            preambleMode
                .Register<NewlineToken>(preambleMode, [])
                .Register<SilentCommentToken>(preambleMode, [])
                .Register<UsingToken>(preambleMode)
                .Register<DoctypeToken>(lineEnd, [])
                .Include(defaultMode);

            tagMode
                .Include(lineEnd)
                .Register<ColonToken>(statementMode)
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

            Preamble = preambleMode;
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
                    .Register<RenderedCommentToken>(lineEnd)
                    .Register<SilentCommentToken>(lineEnd)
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
                    .Register<WhenToken>(lineEnd)
                    .Register<TagToken>(tagMode)
                    .Register<PipeToken>(textMode)
                    .Register<StartTextToken>(textMode, [typeof(TextToken).Name]);
            }
        }
        #endregion

        /// <summary>
        /// Gets the registrations used for namespace imports and the optional doctype at the beginning of a source.
        /// </summary>
        public static ILexerMode Preamble { get; }

        /// <summary>
        /// Gets the registrations used at the beginning of a body statement or after layout.
        /// </summary>
        public static ILexerMode Default { get; }

        /// <summary>
        /// Gets the registrations used at the beginning of a statement.
        /// </summary>
        public static ILexerMode Statement { get; }

        /// <summary>
        /// Gets the registrations allowed after a tag match.
        /// </summary>
        public static ILexerMode Tag { get; }

        /// <summary>
        /// Gets the registrations used inside an attribute list.
        /// </summary>
        public static ILexerMode Attributes { get; }

        /// <summary>
        /// Gets the registrations used inside inline text.
        /// </summary>
        public static ILexerMode Text { get; }

        /// <summary>
        /// Gets the registrations used to enter a pipeless text block.
        /// </summary>
        public static ILexerMode PipelessText { get; }

        /// <summary>
        /// Gets the registrations allowed after a completed line.
        /// </summary>
        public static ILexerMode LineEnd { get; }

        /// <summary>
        /// Extracts tokens from the supplied source using <see cref="Preamble"/> registrations.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="indentationOffset">The indentation width added to structural indentation tokens.</param>
        /// <returns>A lazy sequence of extracted tokens.</returns>
        /// <exception cref="SourceException">Thrown during enumeration when the source cannot be tokenized.</exception>
        public static IEnumerable<Token> Tokenize(SourceReader source, int indentationOffset = 0) =>
            Tokenize(source, Preamble, indentationOffset);

        /// <summary>
        /// Extracts tokens from the supplied source using the specified registrations.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="mode">The initial lexer mode.</param>
        /// <returns>A lazy sequence of extracted tokens.</returns>
        /// <exception cref="SourceException">Thrown during enumeration when the source cannot be tokenized.</exception>
        public static IEnumerable<Token> Tokenize(SourceReader source, ILexerMode mode) =>
            Tokenize(source, mode, indentationOffset: 0);

        /// <summary>
        /// Extracts tokens from the supplied source using the specified registrations and indentation offset.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="mode">The initial lexer mode.</param>
        /// <param name="indentationOffset">The indentation width added to structural indentation tokens.</param>
        /// <returns>A lazy sequence of extracted tokens.</returns>
        /// <exception cref="SourceException">Thrown during enumeration when the source cannot be tokenized.</exception>
        public static IEnumerable<Token> Tokenize(SourceReader source, ILexerMode mode, int indentationOffset)
        {
            LexerState state = new(source, indentationOffset);
            List<Token> tokens = [];

            while (true)
            {
                tokens.Clear();

                if (!mode.TryTokenize(state, tokens, out ILexerMode nextMode))
                    throw new SourceException
                    (
                        string.Format
                        (
                            Resources.Culture,
                            Resources.Lexer_TokenizationFailed,
                            string.Join(", ", mode.ExpectedTokenNames)
                        ),
                        source.Location,
                        source.Document
                    );

                for (int index = 0; index < tokens.Count; index++)
                    yield return tokens[index];

                if (tokens.Count > 0 && tokens[^1] is EosToken)
                    yield break;

                mode = nextMode;
            }
        }
    }
}
