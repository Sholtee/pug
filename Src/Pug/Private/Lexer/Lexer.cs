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
        ///   otherwise                           -&gt; Statement rules
        ///
        /// Statement:
        ///   Eos | Layout                        -&gt; Statement
        ///   Class | Id | DynamicTag | Tag       -&gt; Tag
        ///   Filter                              -&gt; Filter
        ///   Pipe | StartText                    -&gt; Text
        ///   Block | UnbufferedCode | Case        -&gt; LineEnd
        ///   RenderedComment | SilentComment      -&gt; LineEnd
        ///   Extends | Include | MixinBlock       -&gt; LineEnd
        ///   Call | Mixin | Default | Each        -&gt; BlockEnd
        ///   ElseIf | Else | If | While | When    -&gt; BlockEnd
        ///
        /// Tag:
        ///   Eos | Layout                        -&gt; Statement
        ///   Colon                               -&gt; BlockExpansion
        ///   AndAttributes                       -&gt; TagAfterAndAttributes
        ///   Class | Id                          -&gt; Tag
        ///   RenderedExpression | Slash          -&gt; LineEnd
        ///   StartAttributes                     -&gt; Attributes
        ///   StartText                           -&gt; Text
        ///   Dot                                 -&gt; StartPipelessText
        ///
        /// BlockEnd:
        ///   Eos | Layout                        -&gt; Statement
        ///   Colon                               -&gt; BlockExpansion
        ///
        /// BlockExpansion:
        ///   Class | Id | DynamicTag | Tag       -&gt; Tag
        ///   Filter                              -&gt; Filter
        ///   Pipe                                -&gt; Text
        ///   UnbufferedCode | Case               -&gt; LineEnd
        ///   RenderedComment | SilentComment     -&gt; LineEnd
        ///   MixinBlock                          -&gt; LineEnd
        ///   Call | Mixin | Each | If | While    -&gt; BlockEnd
        ///
        /// TagAfterAndAttributes:
        ///   Eos | Layout                        -&gt; Statement
        ///   Colon                               -&gt; BlockExpansion
        ///   RenderedExpression | Slash          -&gt; LineEnd
        ///   StartText                           -&gt; Text
        ///   Dot                                 -&gt; StartPipelessText
        ///
        /// Attributes:
        ///   Attribute                           -&gt; Attributes
        ///   EndAttributes                       -&gt; Tag
        ///
        /// Text:
        ///   StartTagInterpolation               -&gt; TagInterpolation (continuation Text)
        ///   TextInterpolation | Text
        ///                                       -&gt; Text
        ///   Eos | Layout                        -&gt; Statement
        ///
        /// TagInterpolation:
        ///   Class | Id | DynamicTag | Tag       -&gt; TagInterpolationTag
        ///
        /// TagInterpolationTag:
        ///   EndTagInterpolation                 -&gt; continuation
        ///   Colon                               -&gt; TagInterpolation
        ///   AndAttributes                       -&gt; TagInterpolationAfterAndAttributes
        ///   Class | Id                          -&gt; TagInterpolationTag
        ///   Slash                               -&gt; TagInterpolationEnd
        ///   StartAttributes                     -&gt; TagInterpolationAttributes
        ///   StartText                           -&gt; TagInterpolationText
        ///
        /// TagInterpolationAfterAndAttributes:
        ///   EndTagInterpolation                 -&gt; continuation
        ///   Colon                               -&gt; TagInterpolation
        ///   Slash                               -&gt; TagInterpolationEnd
        ///   StartText                           -&gt; TagInterpolationText
        ///
        /// TagInterpolationAttributes:
        ///   Attribute                           -&gt; TagInterpolationAttributes
        ///   EndAttributes                       -&gt; TagInterpolationTag
        ///
        /// TagInterpolationText:
        ///   EndTagInterpolation                 -&gt; continuation
        ///   TextInterpolation | TagInterpolationText
        ///                                       -&gt; TagInterpolationText
        ///
        /// TagInterpolationEnd:
        ///   EndTagInterpolation                 -&gt; continuation
        ///
        /// StartPipelessText:
        ///   StartPipelessText                   -&gt; PipelessText
        ///   Eos | Layout                        -&gt; Statement
        ///
        /// PipelessText:
        ///   StartTagInterpolation               -&gt; TagInterpolation (continuation PipelessText)
        ///   TextInterpolation | PipelessText    -&gt; PipelessText
        ///   Eos | Layout                        -&gt; Statement
        ///
        /// Filter:
        ///   StartAttributes                     -&gt; FilterAttributes
        ///   StartPipelessText                   -&gt; PipelessText
        ///   Eos | Layout                        -&gt; Statement
        ///
        /// FilterAttributes:
        ///   Attribute                           -&gt; FilterAttributes
        ///   EndAttributes                       -&gt; StartPipelessText
        ///
        /// LineEnd:
        ///   Eos | Layout                        -&gt; Statement
        /// </code>
        /// </remarks>
        static Lexer()
        {
            RegistrationSet
                preambleMode = new(),
                statementMode = new(),
                tagMode = new(),
                attributesMode = new(),
                blockEndMode = new(),
                blockExpansionMode = new(),
                filterMode = new(),
                filterAttributesMode = new(),
                textMode = new(),
                startPipelessTextMode = new(),
                pipelessTextMode = new(),
                lineEnd = new(),

                tagInterpolationMode = CreateTagInterpolationMode(textMode),
                pipelessTagInterpolationMode = CreateTagInterpolationMode(pipelessTextMode);

            // Line-end handling accepts only layout or the physical end of the source.
            // Both continue with the statement registrations.
            lineEnd
                .Register<EosToken>(statementMode)
                .Register<LayoutToken>(statementMode, LayoutToken.ExpectedTokenNames);

            blockEndMode
                .Register<ColonToken>(blockExpansionMode)
                .Include(lineEnd);

            // Block expansion accepts exactly one ordinary parsed statement. Composition
            // directives and structural layout remain unavailable in this mode.
            blockExpansionMode
                .Register<UnbufferedCodeToken>(lineEnd)
                .Register<CallToken>(blockEndMode)
                .Register<MixinToken>(blockEndMode)
                .Register<CaseToken>(lineEnd)
                .Register<ClassToken>(tagMode)
                .Register<RenderedCommentToken>(lineEnd)
                .Register<SilentCommentToken>(lineEnd)
                .Register<EachToken>(blockEndMode)
                .Register<FilterToken>(filterMode)
                .Register<IdToken>(tagMode)
                .Register<IfToken>(blockEndMode)
                .Register<DynamicTagToken>(tagMode)
                .Register<MixinBlockToken>(lineEnd)
                .Register<WhileToken>(blockEndMode)
                .Register<TagToken>(tagMode)
                .Register<PipeToken>(textMode);

            statementMode
                .Include(lineEnd)
                .Register<BlockToken>(lineEnd)
                .Register<UnbufferedCodeToken>(lineEnd)
                .Register<CallToken>(blockEndMode)
                .Register<MixinToken>(blockEndMode)
                .Register<CaseToken>(lineEnd)
                .Register<ClassToken>(tagMode)
                .Register<RenderedCommentToken>(lineEnd)
                .Register<SilentCommentToken>(lineEnd)
                .Register<DefaultToken>(blockEndMode)
                .Register<EachToken>(blockEndMode)
                .Register<ElseIfToken>(blockEndMode)
                .Register<ElseToken>(blockEndMode)
                .Register<ExtendsToken>(lineEnd)
                .Register<FilterToken>(filterMode)
                .Register<IdToken>(tagMode)
                .Register<IfToken>(blockEndMode)
                .Register<IncludeToken>(lineEnd)
                .Register<DynamicTagToken>(tagMode)
                .Register<MixinBlockToken>(lineEnd)
                .Register<WhileToken>(blockEndMode)
                .Register<WhenToken>(blockEndMode)
                .Register<TagToken>(tagMode)
                .Register<PipeToken>(textMode)
                .Register<StartTextToken>(textMode, [typeof(TextToken).Name]);

            // A direct newline registration preserves the preamble only while indentation
            // remains unchanged. Other layout transitions fall through to statementMode and
            // therefore close the preamble.
            preambleMode
                .Register<NewlineToken>(preambleMode, [])
                .Register<SilentCommentToken>(preambleMode, [])
                .Register<UsingToken>(preambleMode)
                .Register<DoctypeToken>(lineEnd)
                .Include(statementMode);

            tagMode
                .Include(blockEndMode)
                .Register<AndAttributesToken>
                (
                    next => next
                        .Include(blockEndMode)
                        .Register<RenderedExpressionToken>(lineEnd)
                        .Register<SlashToken>(lineEnd)
                        .Register<StartTextToken>(textMode, [typeof(TextToken).Name])
                        .Register<DotToken>(startPipelessTextMode)
                )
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
                .Register<StartTagInterpolationToken>(tagInterpolationMode)
                .Register<TextInterpolationToken>(textMode)
                .Register<TextToken>(textMode);

            startPipelessTextMode
                .Register<StartPipelessTextToken>(pipelessTextMode, [typeof(PipelessTextToken).Name])
                .Include(lineEnd);

            pipelessTextMode
                .Register<StartTagInterpolationToken>(pipelessTagInterpolationMode)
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
            Statement = statementMode;
            Tag = tagMode;
            Attributes = attributesMode;
            Text = textMode;
            TagInterpolation = tagInterpolationMode;
            PipelessText = startPipelessTextMode;
            LineEnd = lineEnd;

            static RegistrationSet CreateTagInterpolationMode(RegistrationSet continuation)
            {
                RegistrationSet
                    tagMode = new(),
                    attributesMode = new(),
                    textMode = new(),
                    endMode = new(),
                    interpolationMode = new RegistrationSet()
                        .Register<ClassToken>(tagMode)
                        .Register<IdToken>(tagMode)
                        .Register<DynamicTagToken>(tagMode)
                        .Register<TagToken>(tagMode);

                tagMode
                    .Register<EndTagInterpolationToken>(continuation)
                    .Register<ColonToken>(interpolationMode)
                    .Register<AndAttributesToken>
                    (
                        next => next
                            .Register<EndTagInterpolationToken>(continuation)
                            .Register<ColonToken>(interpolationMode)
                            .Register<SlashToken>(endMode)
                            .Register<StartTextToken>(textMode, [typeof(TagInterpolationTextToken).Name])
                    )
                    .Register<ClassToken>(tagMode)
                    .Register<IdToken>(tagMode)
                    .Register<SlashToken>(endMode)
                    .Register<StartAttributesToken>(attributesMode)
                    .Register<StartTextToken>(textMode, [typeof(TagInterpolationTextToken).Name]);

                attributesMode
                    .Register<AttributeToken>(attributesMode)
                    .Register<EndAttributesToken>(tagMode);

                textMode
                    .Register<EndTagInterpolationToken>(continuation)
                    .Register<TextInterpolationToken>(textMode)
                    .Register<TagInterpolationTextToken>(textMode);

                endMode.Register<EndTagInterpolationToken>(continuation);

                return interpolationMode;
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
        /// Gets the registrations used after an inline tag-interpolation opener.
        /// </summary>
        public static ILexerMode TagInterpolation { get; }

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
                            Resources.Token_Expected,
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
