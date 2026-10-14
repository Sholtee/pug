/********************************************************************************
* TokenizedTemplate.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Retains an immutable template body, indexed composition slots, and extracted source headers.
    /// </summary>
    /// <remarks>
    /// <see cref="Usings"/> may contain duplicates. During composition, <see cref="TemplateComposer"/>
    /// removes duplicates.
    /// </remarks>
    internal readonly struct TokenizedTemplate
    {
        #region Private
        private readonly ImmutableArray<Token> _tokens;

        /// <summary>
        /// Derives composition slots and opaque-content state from the current token body.
        /// </summary>
        private static (IReadOnlyList<IncludeSlot> Includes, IReadOnlyList<BlockSlot> Blocks, bool HasOpaqueContent) IndexBody(ImmutableArray<Token> tokens, CancellationToken cancellationToken)
        {
            ImmutableArray<IncludeSlot>.Builder includes = ImmutableArray.CreateBuilder<IncludeSlot>();
            ImmutableArray<BlockSlot>.Builder blocks = ImmutableArray.CreateBuilder<BlockSlot>();
            Stack<int> openBlocks = [];

            bool hasOpaqueContent = false;

            for (int index = 0, indentationWidth = 0, pendingBlock = -1; index < tokens.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                Token token = tokens[index];

                if (pendingBlock >= 0 && token is IndentToken indent)
                {
                    blocks[pendingBlock] = blocks[pendingBlock] with { BodyIndentationWidth = indent.Width };
                    openBlocks.Push(pendingBlock);
                }

                pendingBlock = -1;

                if (token is OutdentToken outdent)
                    while (openBlocks.Count > 0 && blocks[openBlocks.Peek()].BodyIndentationWidth > outdent.Width)
                    {
                        int blockIndex = openBlocks.Pop();
                        blocks[blockIndex] = blocks[blockIndex] with { EndIndex = index + 1 };
                    }

                switch (token)
                {
                    case IncludeToken or IncludePathToken:
                        includes.Add(new IncludeSlot((KeywordValueToken) token, index, indentationWidth));
                        break;

                    case BlockToken block:
                        pendingBlock = blocks.Count;
                        blocks.Add(new BlockSlot(block, index, index + 1, indentationWidth, indentationWidth));
                        break;

                    case ErrorToken:
                        hasOpaqueContent = true;
                        break;

                    case IndentationToken indentation:
                        indentationWidth = indentation.Width;
                        break;
                }
            }

            return (includes.ToImmutable(), blocks.ToImmutable(), hasOpaqueContent);
        }

        private TokenizedTemplate
        (
            ImmutableArray<Token> tokens,
            IReadOnlyCollection<NameSyntax> usings,
            ExtendsToken? extends,
            IReadOnlyCollection<SourceDiagnostic> diagnostics,
            bool isValid,
            CancellationToken cancellationToken
        )
        {
            _tokens = tokens;
            Body = tokens;
            Usings = usings;
            Extends = extends;
            Diagnostics = diagnostics;
            IsValid = isValid;
            (Includes, Blocks, HasOpaqueContent) = IndexBody(tokens, cancellationToken);
        }

        /// <summary>
        /// Splices and rebases a token range, then indexes the resulting body.
        /// </summary>
        private TokenizedTemplate ReplaceRange
        (
            int startIndex,
            int endIndex,
            TokenizedTemplate content,
            int contentStartIndex,
            int contentEndIndex,
            int indentationOffset,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();

            int length = _tokens.Length - (endIndex - startIndex) + contentEndIndex - contentStartIndex;

            ImmutableArray<Token>.Builder tokens = ImmutableArray.CreateBuilder<Token>(length);
            tokens.AddRange(_tokens.AsSpan(0, startIndex));

            for (int index = contentStartIndex; index < contentEndIndex; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                tokens.Add(content._tokens[index].Rebase(indentationOffset));
            }

            tokens.AddRange(_tokens.AsSpan(endIndex, _tokens.Length - endIndex));

            return new TokenizedTemplate
            (
                tokens.MoveToImmutable(),
                Usings,
                Extends,
                Diagnostics,
                IsValid,
                cancellationToken
            );
        }
        #endregion

        /// <summary>
        /// Identifies an ordinary or filtered include directive in one template snapshot.
        /// </summary>
        /// <param name="Declaration">The original include or literal-path token, including its source location.</param>
        /// <param name="Index">The directive's index in <see cref="Body"/>.</param>
        /// <param name="IndentationWidth">The absolute indentation at the insertion point.</param>
        public readonly record struct IncludeSlot(KeywordValueToken Declaration, int Index, int IndentationWidth);

        /// <summary>
        /// Identifies a block declaration, its body, and its indentation envelope in one template snapshot.
        /// </summary>
        /// <remarks>
        /// All end indexes are exclusive. A block consists of its declaration alone or a declaration followed
        /// by an opening indent, body, and closing outdent. Body boundaries are derived from that envelope.
        /// Nested blocks remain separate slots in source order.
        /// </remarks>
        /// <param name="Declaration">The original declaration, including its name, mode, and source location.</param>
        /// <param name="StartIndex">The declaration's index in <see cref="Body"/>.</param>
        /// <param name="EndIndex">The first index after the entire block, including its closing outdent.</param>
        /// <param name="IndentationWidth">The absolute indentation of the declaration.</param>
        /// <param name="BodyIndentationWidth">The absolute indentation at which the body starts.</param>
        public readonly record struct BlockSlot
        (
            BlockToken Declaration,
            int StartIndex,
            int EndIndex,
            int IndentationWidth,
            int BodyIndentationWidth
        )
        {
            /// <summary>
            /// Gets the first token inside the indentation envelope, or <see cref="EndIndex"/> for a declaration-only block.
            /// </summary>
            public int BodyStartIndex => EndIndex == StartIndex + 1 ? EndIndex : StartIndex + 2;

            /// <summary>
            /// Gets the first index after the body, before the closing outdent when present.
            /// </summary>
            public int BodyEndIndex => EndIndex == StartIndex + 1 ? EndIndex : EndIndex - 1;
        }

        /// <summary>
        /// Gets the immutable source tokens remaining after header extraction, including opaque recovery markers.
        /// </summary>
        public IReadOnlyList<Token> Body { get; }

        /// <summary>
        /// Gets the normalized namespace imports extracted from the source preamble, retaining duplicates.
        /// </summary>
        public IReadOnlyCollection<NameSyntax> Usings { get; }

        /// <summary>
        /// Gets the recognized inheritance directive from the source header, or <see langword="null"/> when none was extracted.
        /// </summary>
        public ExtendsToken? Extends { get; }

        /// <summary>
        /// Gets a read-only snapshot of the lexing diagnostics belonging only to this source.
        /// </summary>
        /// <remarks>
        /// Replacement preserves this snapshot; the composer owns merging diagnostics from referenced sources.
        /// </remarks>
        public IReadOnlyCollection<SourceDiagnostic> Diagnostics { get; }

        /// <summary>
        /// Gets whether this source's lexing diagnostics contain no errors, regardless of errors from other sources.
        /// </summary>
        public bool IsValid { get; }

        /// <summary>
        /// Gets the ordinary and filtered include slots in body order.
        /// </summary>
        public IReadOnlyList<IncludeSlot> Includes { get; }

        /// <summary>
        /// Gets all block slots, including nested declarations, in body order.
        /// </summary>
        public IReadOnlyList<BlockSlot> Blocks { get; }

        /// <summary>
        /// Gets whether the current body contains opaque recovery content that may hide composition directives.
        /// </summary>
        /// <remarks>
        /// Unlike <see cref="IsValid"/>, this describes the effective body and changes when recovery tokens are replaced.
        /// </remarks>
        public bool HasOpaqueContent { get; }

        /// <summary>
        /// Replaces an include directive with a template body at the include's indentation.
        /// </summary>
        /// <remarks>
        /// The slot must belong to this snapshot. Slots are rediscovered from the resulting body;
        /// subsequent replacements must use slots from the returned snapshot.
        /// Content must have a zero-offset body and a terminal end-of-source token, which is not inserted.
        /// Headers and source diagnostics are retained from this template; the composer owns merging source metadata
        /// and resolving any directives in the inserted content.
        /// </remarks>
        /// <param name="slot">The include slot to replace.</param>
        /// <param name="content">The content to insert.</param>
        /// <param name="cancellationToken">Cancellation for copying tokens and indexing the resulting body.</param>
        public TokenizedTemplate ReplaceInclude(IncludeSlot slot, TokenizedTemplate content, CancellationToken cancellationToken = default) => ReplaceRange
        (
            slot.Index,
            slot.Index + 1,
            content,
            0,
            content._tokens.Length - 1,
            slot.IndentationWidth,
            cancellationToken
        );

        /// <summary>
        /// Replaces a block body with another block body while retaining the target declaration.
        /// </summary>
        /// <remarks>
        /// Both slots must belong to their respective snapshots. The donor's indentation envelope and source spans
        /// are transplanted at the target declaration's indentation. Slots are rediscovered from the resulting body,
        /// and the target remains addressable in the returned snapshot.
        /// This performs replacement regardless of the donor declaration's mode; operation selection belongs to the composer.
        /// Headers and source diagnostics are retained from this template.
        /// </remarks>
        /// <param name="slot">The target block slot.</param>
        /// <param name="content">The template containing the donor block.</param>
        /// <param name="contentSlot">The block whose body supplies the replacement.</param>
        /// <param name="cancellationToken">Cancellation for copying tokens and indexing the resulting body.</param>
        public TokenizedTemplate ReplaceBlock(BlockSlot slot, TokenizedTemplate content, BlockSlot contentSlot, CancellationToken cancellationToken = default) => ReplaceRange
        (
            slot.StartIndex + 1,
            slot.EndIndex,
            content,
            contentSlot.StartIndex + 1,
            contentSlot.EndIndex,
            slot.IndentationWidth - contentSlot.IndentationWidth,
            cancellationToken
        );

        /// <summary>
        /// Reports lexing diagnostics, extracts trustworthy headers, and indexes the recovered body.
        /// </summary>
        /// <remarks>
        /// The first error marker ends header recognition and remains in the body with all following tokens.
        /// Slot discovery preserves duplicates and does not resolve references or validate inheritance operations.
        /// The retained diagnostic snapshot belongs only to this source.
        /// </remarks>
        public static TokenizedTemplate Create(SourceReader source, DiagnosticBag diagnostics, CSharpParseOptions? parseOptions, CancellationToken cancellation)
        {
            int
                diagnosticCheckpoint = diagnostics.Count,
                errorCheckpoint = diagnostics.ErrorCount;

            ImmutableArray<Token>.Builder tokens = ImmutableArray.CreateBuilder<Token>();
            ImmutableArray<NameSyntax>.Builder usings = ImmutableArray.CreateBuilder<NameSyntax>();

            ExtendsToken? extends = null;
            bool inPreamble = true;

            foreach (Token token in Lexer.Tokenize(source, diagnostics, 0, parseOptions, cancellation))
            {
                cancellation.ThrowIfCancellationRequested();

                if (inPreamble)
                {
                    switch (token)
                    {
                        case NewlineToken or SilentCommentToken:
                            if (usings.Count is 0 && extends is null)
                                tokens.Add(token);
                            continue;

                        case UsingToken @using when extends is null:
                            tokens.Clear();
                            usings.Add(@using.Value.WithoutTrivia().NormalizeWhitespace());
                            continue;

                        case ExtendsToken parent when extends is null:
                            tokens.Clear();
                            extends = parent;
                            continue;
                    }

                    inPreamble = false;
                }

                tokens.Add(token);
            }

            return new TokenizedTemplate
            (
                tokens.ToImmutable(),
                usings.ToImmutable(),
                extends,
                diagnostics.ToReadOnlyList(diagnosticCheckpoint),
                diagnostics.ErrorCount == errorCheckpoint,
                cancellation
            );
        }
    }
}
