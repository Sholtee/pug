/********************************************************************************
* Lexer.cs                                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Lexer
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
        /// Attributes:
        ///   AttributeSpread | Attribute         -&gt; Attributes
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
        ///   Class | Id                          -&gt; TagInterpolationTag
        ///   Slash                               -&gt; TagInterpolationEnd
        ///   StartAttributes                     -&gt; TagInterpolationAttributes
        ///   StartText                           -&gt; TagInterpolationText
        ///
        /// TagInterpolationAttributes:
        ///   AttributeSpread | Attribute         -&gt; TagInterpolationAttributes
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
            LexerMode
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
                .RegisterComposite(EosToken.TryTokenize, statementMode, typeof(EosToken).Name)
                .RegisterComposite(LayoutToken.TryTokenize, statementMode, LayoutToken.ExpectedTokenNames);

            blockEndMode
                .Register<ColonToken>(ColonToken.TryTokenize, blockExpansionMode)
                .Include(lineEnd);

            // Block expansion is the shared ordinary parsed-statement subset. Composition
            // directives and structural layout remain available only in statementMode.
            blockExpansionMode
                .Register<UnbufferedCodeToken>(UnbufferedCodeToken.TryTokenize, lineEnd)
                .Register<CallToken>(CallToken.TryTokenize, blockEndMode)
                .Register<MixinToken>(MixinToken.TryTokenize, blockEndMode)
                .Register<CaseToken>(CaseToken.TryTokenize, lineEnd)
                .Register<ClassToken>(ClassToken.TryTokenize, tagMode)
                .Register<RenderedCommentToken>(RenderedCommentToken.TryTokenize, lineEnd)
                .Register<SilentCommentToken>(SilentCommentToken.TryTokenize, lineEnd)
                .Register<EachToken>(EachToken.TryTokenize, blockEndMode)
                .Register<FilterToken>(FilterToken.TryTokenize, filterMode)
                .Register<IdToken>(IdToken.TryTokenize, tagMode)
                .Register<IfToken>(IfToken.TryTokenize, blockEndMode)
                .Register<DynamicTagToken>(DynamicTagToken.TryTokenize, tagMode)
                .Register<MixinBlockToken>(MixinBlockToken.TryTokenize, lineEnd)
                .Register<WhileToken>(WhileToken.TryTokenize, blockEndMode)
                .Register<TagToken>(TagToken.TryTokenize, tagMode)
                .Register<PipeToken>(PipeToken.TryTokenize, textMode);

            statementMode
                .Include(lineEnd)
                .Register<BlockToken>(BlockToken.TryTokenize, lineEnd)
                .Register<DefaultToken>(DefaultToken.TryTokenize, blockEndMode)
                .Register<ElseIfToken>(ElseIfToken.TryTokenize, blockEndMode)
                .Register<ElseToken>(ElseToken.TryTokenize, blockEndMode)
                .Register<ExtendsToken>(ExtendsToken.TryTokenize, lineEnd)
                .Register<IncludeToken>(IncludeToken.TryTokenize, lineEnd)
                .Register<WhenToken>(WhenToken.TryTokenize, blockEndMode)
                .Include(blockExpansionMode)
                .Register<StartTextToken>(StartTextToken.TryTokenize, textMode, typeof(TextToken).Name);

            // A direct newline registration preserves the preamble only while indentation
            // remains unchanged. Other layout transitions fall through to statementMode and
            // therefore close the preamble.
            preambleMode
                .Register<NewlineToken>(NewlineToken.TryTokenize, preambleMode)
                .Register<SilentCommentToken>(SilentCommentToken.TryTokenize, preambleMode)
                .Register<UsingToken>(UsingToken.TryTokenize, preambleMode)
                .Register<DoctypeToken>(DoctypeToken.TryTokenize, lineEnd)
                .Include(statementMode);

            tagMode
                .Include(blockEndMode)
                .Register<AndAttributesToken>(AndAttributesToken.TryTokenize, tagMode, [])
                .Register<ClassToken>(ClassToken.TryTokenize, tagMode)
                .Register<RenderedExpressionToken>(RenderedExpressionToken.TryTokenize, lineEnd)
                .Register<IdToken>(IdToken.TryTokenize, tagMode)
                .Register<SlashToken>(SlashToken.TryTokenize, lineEnd)
                .Register<StartAttributesToken>(StartAttributesToken.TryTokenize, attributesMode)
                .Register<StartTextToken>(StartTextToken.TryTokenize, textMode, typeof(TextToken).Name)
                .Register<DotToken>(DotToken.TryTokenize, startPipelessTextMode);

            attributesMode
                .Register<EscapedAttributeSpreadToken>(EscapedAttributeSpreadToken.TryTokenize, attributesMode)
                .Register<AttributeSpreadToken>(AttributeSpreadToken.TryTokenize, attributesMode)
                .Register<AttributeToken>(AttributeToken.TryTokenize, attributesMode)
                .Register<EndAttributesToken>(EndAttributesToken.TryTokenize, tagMode);

            // These are the steady-state registrations for inline text. They intentionally
            // omit StartTextToken because leading spaces here are text content.
            textMode
                .Include(lineEnd)
                .Register<StartTagInterpolationToken>(StartTagInterpolationToken.TryTokenize, tagInterpolationMode)
                .Register<TextInterpolationToken>(TextInterpolationToken.TryTokenize, textMode)
                .Register<TextToken>(TextToken.TryTokenize, textMode);

            startPipelessTextMode
                .Register<StartPipelessTextToken>(StartPipelessTextToken.TryTokenize, pipelessTextMode, typeof(PipelessTextToken).Name)
                .Include(lineEnd);

            pipelessTextMode
                .Register<StartTagInterpolationToken>(StartTagInterpolationToken.TryTokenize, pipelessTagInterpolationMode)
                .Register<TextInterpolationToken>(TextInterpolationToken.TryTokenize, pipelessTextMode)
                .Register<PipelessTextToken>(PipelessTextToken.TryTokenize, pipelessTextMode)
                .Include(lineEnd);

            filterMode
                .Register<StartAttributesToken>(StartAttributesToken.TryTokenize, filterAttributesMode)
                .Include(startPipelessTextMode);

            filterAttributesMode
                .Register<AttributeToken>(AttributeToken.TryTokenize, filterAttributesMode)
                .Register<EndAttributesToken>(EndAttributesToken.TryTokenize, startPipelessTextMode);

            Preamble = preambleMode.Freeze();
            Statement = statementMode.Freeze();
            Tag = tagMode.Freeze();
            Attributes = attributesMode.Freeze();
            Text = textMode.Freeze();
            TagInterpolation = tagInterpolationMode.Freeze();
            PipelessText = startPipelessTextMode.Freeze();
            LineEnd = lineEnd.Freeze();

            static LexerMode CreateTagInterpolationMode(LexerMode continuation)
            {
                LexerMode
                    tagMode = new(),
                    attributesMode = new(),
                    textMode = new(),
                    endMode = new(),
                    interpolationMode = new();

                interpolationMode
                    .Register<ClassToken>(ClassToken.TryTokenize, tagMode)
                    .Register<IdToken>(IdToken.TryTokenize, tagMode)
                    .Register<DynamicTagToken>(DynamicTagToken.TryTokenize, tagMode)
                    .Register<TagToken>(TagToken.TryTokenize, tagMode);

                tagMode
                    .Register<EndTagInterpolationToken>(EndTagInterpolationToken.TryTokenize, continuation)
                    .Register<ColonToken>(ColonToken.TryTokenize, interpolationMode)
                    .Register<AndAttributesToken>(AndAttributesToken.TryTokenize, tagMode, [])
                    .Register<ClassToken>(ClassToken.TryTokenize, tagMode)
                    .Register<IdToken>(IdToken.TryTokenize, tagMode)
                    .Register<SlashToken>(SlashToken.TryTokenize, endMode)
                    .Register<StartAttributesToken>(StartAttributesToken.TryTokenize, attributesMode)
                    .Register<StartTextToken>(StartTextToken.TryTokenize, textMode, typeof(TagInterpolationTextToken).Name);

                attributesMode
                    .Register<EscapedAttributeSpreadToken>(EscapedAttributeSpreadToken.TryTokenize, attributesMode)
                    .Register<AttributeSpreadToken>(AttributeSpreadToken.TryTokenize, attributesMode)
                    .Register<AttributeToken>(AttributeToken.TryTokenize, attributesMode)
                    .Register<EndAttributesToken>(EndAttributesToken.TryTokenize, tagMode);

                textMode
                    .Register<EndTagInterpolationToken>(EndTagInterpolationToken.TryTokenize, continuation)
                    .Register<TextInterpolationToken>(TextInterpolationToken.TryTokenize, textMode)
                    .Register<TagInterpolationTextToken>(TagInterpolationTextToken.TryTokenize, textMode);

                endMode.Register<EndTagInterpolationToken>(EndTagInterpolationToken.TryTokenize, continuation);

                return interpolationMode;
            }
        }
        #endregion

        /// <summary>
        /// Gets the lexer mode used for namespace imports and the optional doctype at the beginning of a source.
        /// </summary>
        public static LexerMode Preamble { get; }

        /// <summary>
        /// Gets the lexer mode used at the beginning of a body statement or after layout.
        /// </summary>
        public static LexerMode Statement { get; }

        /// <summary>
        /// Gets the lexer mode enabled after a tag match.
        /// </summary>
        public static LexerMode Tag { get; }

        /// <summary>
        /// Gets the lexer mode used inside an attribute list.
        /// </summary>
        public static LexerMode Attributes { get; }

        /// <summary>
        /// Gets the lexer mode used inside inline text.
        /// </summary>
        public static LexerMode Text { get; }

        /// <summary>
        /// Gets the lexer mode enabled after an inline tag-interpolation opener.
        /// </summary>
        public static LexerMode TagInterpolation { get; }

        /// <summary>
        /// Gets the lexer mode used to enter a pipeless text block.
        /// </summary>
        public static LexerMode PipelessText { get; }

        /// <summary>
        /// Gets the lexer mode enabled after a completed line.
        /// </summary>
        public static LexerMode LineEnd { get; }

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
        public static IEnumerable<Token> Tokenize(SourceReader source, LexerMode mode) =>
            Tokenize(source, mode, indentationOffset: 0);

        /// <summary>
        /// Extracts tokens from the supplied source using the specified registrations and indentation offset.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="mode">The initial lexer mode.</param>
        /// <param name="indentationOffset">The indentation width added to structural indentation tokens.</param>
        /// <returns>A lazy sequence of extracted tokens.</returns>
        /// <exception cref="SourceException">Thrown during enumeration when the source cannot be tokenized.</exception>
        public static IEnumerable<Token> Tokenize(SourceReader source, LexerMode mode, int indentationOffset)
        {
            LexerState state = new(source, indentationOffset);
            List<Token> tokens = [];

            while (true)
            {
                tokens.Clear();

                if (!mode.TryTokenize(state, tokens, out LexerMode nextMode))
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
