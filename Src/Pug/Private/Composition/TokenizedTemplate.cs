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
    using Properties;

    /// <summary>
    /// Retains an immutable template body, indexed composition slots, and extracted source headers.
    /// </summary>
    /// <remarks>
    /// <see cref="Usings"/> may contain duplicates. During composition, <see cref="TemplateComposer"/>
    /// removes duplicates.
    /// </remarks>
    internal sealed class TokenizedTemplate
    {
        #region Private
        private readonly ImmutableArray<Token> _tokens;

        /// <summary>
        /// Copies a source range, rebasing only indentation tokens.
        /// </summary>
        private static void AppendRange
        (
            ImmutableArray<Token>.Builder output,
            TokenizedTemplate content,
            int start,
            int end,
            int indentationOffset,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();

            for (int index = start; index < end; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                output.Add
                (
                    content._tokens[index].Rebase(indentationOffset)
                );
            }
        }

        /// <summary>
        /// Derives composition slots and opaque-content state from the current token body.
        /// </summary>
        private (IReadOnlyList<IncludeSlot> Includes, ImmutableArray<BlockSlot> Blocks, bool HasOpaqueContent) IndexBody(ImmutableArray<Token> tokens, CancellationToken cancellationToken)
        {
            ImmutableArray<IncludeSlot>.Builder includes = ImmutableArray.CreateBuilder<IncludeSlot>();
            ImmutableArray<BlockSlot>.Builder blocks = ImmutableArray.CreateBuilder<BlockSlot>(0);
            Stack<int> openBlocks = [];

            bool hasOpaqueContent = false;

            for (int index = 0, indentationWidth = 0; index < tokens.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                Token token = tokens[index];

                if (token is IndentToken indent && blocks.Count > 0 && blocks[^1].StartIndex == index - 1)
                {
                    int blockIndex = blocks.Count - 1;
                    BlockSlot slot = blocks[blockIndex];
                    blocks[blockIndex] = new BlockSlot
                    (
                        this,
                        slot.Declaration,
                        slot.StartIndex,
                        slot.EndIndex,
                        slot.IndentationWidth,
                        indent.Width
                    );
                    openBlocks.Push(blockIndex);
                }

                if (token is OutdentToken outdent)
                    while (openBlocks.Count > 0 && blocks[openBlocks.Peek()].BodyIndentationWidth > outdent.Width)
                    {
                        int blockIndex = openBlocks.Pop();
                        BlockSlot slot = blocks[blockIndex];
                        blocks[blockIndex] = new BlockSlot
                        (
                            this,
                            slot.Declaration,
                            slot.StartIndex,
                            index + 1,
                            slot.IndentationWidth,
                            slot.BodyIndentationWidth
                        );
                    }

                switch (token)
                {
                    case IncludeToken or IncludePathToken:
                        includes.Add
                        (
                            new IncludeSlot(this, token, index, indentationWidth)
                        );
                        break;

                    case BlockToken block:
                        blocks.Add(new BlockSlot(this, block, index, index + 1, indentationWidth, indentationWidth));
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

        /// <summary>
        /// Normalizes the body before publishing a newly created or edited snapshot.
        /// </summary>
        private IReadOnlyList<Token> NormalizeBody(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (Blocks.Length is 0)
                return _tokens;

            List<Token> output = new(_tokens.Length);
            Token? boundary = null;
            int blockIndex = 0;

            Emit(0, _tokens.Length, 0);
            return output;

            void Emit(int start, int end, int indentationOffset)
            {
                for (int index = start; index < end;)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (blockIndex < Blocks.Length && Blocks[blockIndex].StartIndex == index)
                    {
                        BlockSlot block = Blocks[blockIndex++];
                        int firstToken = output.Count;
                        Emit(block.BodyStartIndex, block.BodyEndIndex, indentationOffset + block.IndentationWidth - block.BodyIndentationWidth);

                        if (output.Count > firstToken)
                            boundary = _tokens[block.EndIndex - 1];

                        index = block.EndIndex;
                        continue;
                    }

                    Token token = _tokens[index++].Rebase(indentationOffset);

                    if (boundary is not null && token is not (LayoutToken or EosToken) && output[^1] is not LayoutToken)
                        output.Add(new NewlineToken { SourceSpan = boundary.SourceSpan });

                    boundary = null;
                    output.Add(token);
                }
            }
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
            Usings = usings;
            Extends = extends;
            Diagnostics = diagnostics;
            IsValid = isValid;
            (Includes, Blocks, HasOpaqueContent) = IndexBody(tokens, cancellationToken);
            Body = NormalizeBody(cancellationToken);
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

            ImmutableArray<Token>.Builder tokens = ImmutableArray.CreateBuilder<Token>
            (
                _tokens.Length - (endIndex - startIndex) + contentEndIndex - contentStartIndex
            );

            tokens.AddRange
            (
                _tokens.AsSpan(0, startIndex)
            );

            AppendRange
            (
                tokens,
                content,
                contentStartIndex,
                contentEndIndex,
                indentationOffset,
                cancellationToken
            );

            tokens.AddRange
            (
                _tokens.AsSpan(endIndex, _tokens.Length - endIndex)
            );

            return WithTokens(tokens.MoveToImmutable(), cancellationToken);
        }

        /// <summary>
        /// Creates a snapshot with new tokens while retaining the source metadata.
        /// </summary>
        private TokenizedTemplate WithTokens(ImmutableArray<Token> tokens, CancellationToken cancellationToken) => new
        (
            tokens,
            Usings,
            Extends,
            Diagnostics,
            IsValid,
            cancellationToken
        );
        #endregion

        /// <summary>
        /// Identifies an ordinary or filtered include directive in one template snapshot.
        /// </summary>
        /// <param name="owner">The template snapshot containing the directive.</param>
        /// <param name="declaration">The original include or literal-path token.</param>
        /// <param name="index">The directive's index in the owning template's body.</param>
        /// <param name="indentationWidth">The absolute indentation at the insertion point.</param>
        public readonly struct IncludeSlot(TokenizedTemplate owner, Token declaration, int index, int indentationWidth)
        {
            private readonly TokenizedTemplate _owner = owner;

            /// <summary>
            /// Gets the original include or literal-path token, including its source location.
            /// </summary>
            public Token Declaration { get; } = declaration;

            /// <summary>
            /// Gets the directive's index in the owning template's body.
            /// </summary>
            public int Index { get; } = index;

            /// <summary>
            /// Gets the absolute indentation at the insertion point.
            /// </summary>
            public int IndentationWidth { get; } = indentationWidth;

            /// <summary>
            /// Replaces this include directive with a template body at the include's indentation.
            /// </summary>
            /// <remarks>
            /// Returns a new template without changing the owning snapshot. Subsequent replacements must use
            /// slots from the returned template. Content must have a zero-offset body and a terminal
            /// end-of-source token, which is not inserted. Headers and source diagnostics are retained from
            /// the owning template; the composer owns merging source metadata and resolving inserted directives.
            /// </remarks>
            /// <param name="content">The content to insert.</param>
            /// <param name="cancellationToken">Cancellation for copying tokens and indexing the resulting body.</param>
            public TokenizedTemplate Replace(TokenizedTemplate content, CancellationToken cancellationToken = default) => _owner.ReplaceRange
            (
                Index,
                Index + 1,
                content,
                0,
                content._tokens.Length - 1,
                IndentationWidth,
                cancellationToken
            );
        }

        /// <summary>
        /// Identifies a block declaration, its body, and its indentation envelope in one template snapshot.
        /// </summary>
        /// <remarks>
        /// All end indexes are exclusive. A block consists of its declaration alone or a declaration followed
        /// by an opening indent, body, and closing outdent. Body boundaries are derived from that envelope.
        /// Nested blocks remain separate slots in source order.
        /// </remarks>
        /// <param name="owner">The template snapshot containing the block.</param>
        /// <param name="declaration">The original block declaration.</param>
        /// <param name="startIndex">The declaration's index in the owning template's body.</param>
        /// <param name="endIndex">The first index after the block, including its closing outdent.</param>
        /// <param name="indentationWidth">The absolute indentation of the declaration.</param>
        /// <param name="bodyIndentationWidth">The absolute indentation at which the body starts.</param>
        public readonly struct BlockSlot
        (
            TokenizedTemplate owner,
            BlockToken declaration,
            int startIndex,
            int endIndex,
            int indentationWidth,
            int bodyIndentationWidth
        )
        {
            #region Private
            private readonly TokenizedTemplate _owner = owner;

            private bool HasTrailingNewline => _owner._tokens[BodyEndIndex - 1] is NewlineToken;

            private void AppendBody(ImmutableArray<Token>.Builder output, int indentationWidth, CancellationToken cancellationToken)
            {
                AppendRange
                (
                    output,
                    _owner,
                    BodyStartIndex,
                    BodyEndIndex,
                    indentationWidth - BodyIndentationWidth,
                    cancellationToken
                );

                if (!HasTrailingNewline)
                    output.Add(new NewlineToken { SourceSpan = _owner._tokens[EndIndex - 1].SourceSpan });
            }

            private TokenizedTemplate Combine(BlockSlot content, bool prepend, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                int contentBodyLength = content.BodyEndIndex - content.BodyStartIndex;
                if (contentBodyLength == 0)
                    return _owner;

                if (BodyStartIndex == BodyEndIndex)
                    return Replace(content, cancellationToken);

                (BlockSlot first, BlockSlot last) = prepend ? (content, this) : (this, content);

                ImmutableArray<Token>.Builder tokens = ImmutableArray.CreateBuilder<Token>
                (
                    _owner._tokens.Length + contentBodyLength + (first.HasTrailingNewline ? 0 : 1) + (last.HasTrailingNewline ? 0 : 1)
                );

                tokens.AddRange(_owner._tokens.AsSpan(0, BodyStartIndex));
                first.AppendBody(tokens, BodyIndentationWidth, cancellationToken);
                last.AppendBody(tokens, BodyIndentationWidth, cancellationToken);
                tokens.AddRange(_owner._tokens.AsSpan(BodyEndIndex, _owner._tokens.Length - BodyEndIndex));

                return _owner.WithTokens(tokens.MoveToImmutable(), cancellationToken);
            }

            private TokenizedTemplate Replace(BlockSlot content, CancellationToken cancellationToken) => _owner.ReplaceRange
            (
                StartIndex + 1,
                EndIndex,
                content._owner,
                content.StartIndex + 1,
                content.EndIndex,
                IndentationWidth - content.IndentationWidth,
                cancellationToken
            );
            #endregion

            /// <summary>
            /// Gets the original declaration, including its name, mode, and source location.
            /// </summary>
            public BlockToken Declaration { get; } = declaration;

            /// <summary>
            /// Gets the declaration's index in the owning template's body.
            /// </summary>
            public int StartIndex { get; } = startIndex;

            /// <summary>
            /// Gets the first index after the entire block, including its closing outdent.
            /// </summary>
            public int EndIndex { get; } = endIndex;

            /// <summary>
            /// Gets the absolute indentation of the declaration.
            /// </summary>
            public int IndentationWidth { get; } = indentationWidth;

            /// <summary>
            /// Gets the absolute indentation at which the body starts.
            /// </summary>
            public int BodyIndentationWidth { get; } = bodyIndentationWidth;

            /// <summary>
            /// Gets the first token inside the indentation envelope, or <see cref="EndIndex"/> for a declaration-only block.
            /// </summary>
            public int BodyStartIndex => EndIndex == StartIndex + 1 ? EndIndex : StartIndex + 2;

            /// <summary>
            /// Gets the first index after the body, before the closing outdent when present.
            /// </summary>
            public int BodyEndIndex => EndIndex == StartIndex + 1 ? EndIndex : EndIndex - 1;

            /// <summary>
            /// Applies another block's declared operation while retaining the target declaration.
            /// </summary>
            /// <remarks>
            /// Each slot supplies its owning snapshot. The donor's content retains its source spans
            /// and is rebased to the target's indentation. Returns a new template without
            /// changing either snapshot; subsequent operations must use slots from the returned template.
            /// The target remains addressable in the returned template. The donor declaration's mode selects
            /// whether its body replaces, appends to, or prepends to the target body.
            /// Concatenation inserts structural newlines at body boundaries; later edits may leave redundant newlines.
            /// Headers and source diagnostics are retained from the target's owning template.
            /// </remarks>
            /// <param name="content">The block whose declaration and body supply the operation.</param>
            /// <param name="cancellationToken">Cancellation for copying tokens and indexing the resulting body.</param>
            public TokenizedTemplate Apply(BlockSlot content, CancellationToken cancellationToken = default) => content.Declaration.Mode switch
            {
                BlockMode.Prepend => Combine(content, true, cancellationToken),
                BlockMode.Append => Combine(content, false, cancellationToken),
                _ => Replace(content, cancellationToken)
            };

        }

        /// <summary>
        /// Gets the normalized body, prepared when this snapshot is created or edited.
        /// Block declarations are omitted and indentation is rebased; slots remain available for later edits.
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
        /// Gets a read-only snapshot of the lexing and directive-placement diagnostics belonging only to this source.
        /// </summary>
        /// <remarks>
        /// Replacement preserves this snapshot; the composer owns merging diagnostics from referenced sources.
        /// </remarks>
        public IReadOnlyCollection<SourceDiagnostic> Diagnostics { get; }

        /// <summary>
        /// Gets whether this source's diagnostics contain no errors, regardless of errors from other sources.
        /// </summary>
        public bool IsValid { get; }

        /// <summary>
        /// Gets the ordinary and filtered include slots in body order.
        /// </summary>
        public IReadOnlyList<IncludeSlot> Includes { get; }

        /// <summary>
        /// Gets all block slots, including nested declarations, in body order.
        /// </summary>
        public ImmutableArray<BlockSlot> Blocks { get; }

        /// <summary>
        /// Gets whether the current body contains opaque recovery content that may hide composition directives.
        /// </summary>
        /// <remarks>
        /// Unlike <see cref="IsValid"/>, this describes the effective body and changes when recovery tokens are replaced.
        /// </remarks>
        public bool HasOpaqueContent { get; }

        /// <summary>
        /// Reports source diagnostics, extracts trustworthy headers, and indexes the recovered body.
        /// </summary>
        /// <remarks>
        /// The first error marker ends header recognition and remains in the body with all following tokens.
        /// Slot discovery preserves duplicates and does not resolve references or validate inheritance operations.
        /// Misplaced inheritance directives are reported before composition can discard their containing bodies.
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

                if (token is ExtendsToken invalidExtends)
                    diagnostics.AddCompositionError(Resources.TemplateTokenReader_InvalidExtends, invalidExtends.SourceSpan.Start, invalidExtends.SourceSpan.Document);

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
