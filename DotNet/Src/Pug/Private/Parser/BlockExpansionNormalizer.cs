/********************************************************************************
* BlockExpansionNormalizer.cs                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Gives colon expansions the same block boundaries as indented bodies for parsing and error recovery.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Physical indentation alone cannot identify which statement owns a branch.
    /// After <c>if a: if b: p</c>, the first <c>else</c> belongs to <c>if b</c>
    /// and a second belongs to <c>if a</c>. An outdent between them lets recovery
    /// skip a damaged inner conditional without discarding the outer alternative.
    /// </para>
    /// <para>
    /// Tag interpolation introduces its own boundary. In <c>div: p #[strong: em Hello] world</c>,
    /// the closing <c>]</c> ends only the expansion inside <c>strong</c>, so <c>world</c>
    /// stays in the paragraph.
    /// </para>
    /// </remarks>
    internal static class BlockExpansionNormalizer
    {
        private readonly record struct Expansion(int Depth, BranchKind Outer, BranchKind Accepted);

        /// <summary>
        /// Streams the composed tokens with synthetic layout around block expansions.
        /// </summary>
        /// <remarks>
        /// A synthetic indent takes the span of the colon it replaces. The matching outdent has a
        /// zero-width span so diagnostics can point to the boundary without including the next token.
        /// </remarks>
        public static IEnumerable<Token> Normalize(IReadOnlyList<Token> source)
        {
            Stack<Expansion>? expansions = null;
            Token? previous = null;
            int
                layoutDepth = 0,
                interpolationDepth = 0,
                width = 0;

            for (int index = 0; index < source.Count; index++)
            {
                Token token = source[index];
                int depth = layoutDepth + interpolationDepth;

                if
                (
                    token is ColonToken &&
                    index + 1 < source.Count &&
                    source[index + 1] is Token child and not (LayoutToken or EosToken)
                )
                {
                    expansions ??= [];
                    BranchKind outer = Alternatives(previous);
                    if (expansions.Count > 0 && expansions.Peek().Depth == depth)
                        outer |= expansions.Peek().Outer;

                    // Keep unclaimed alternatives beside a damaged child so its recovery
                    // can skip them without hiding any branch an outer statement can take.
                    BranchKind accepted = Alternatives(child);
                    if (accepted is not BranchKind.None)
                        accepted |= ConditionalNode.Alternatives & ~outer;

                    // Synthetic layout changes the parser's depth, leaving the source width intact.
                    yield return new IndentToken { SourceSpan = token.SourceSpan, Width = width };
                    expansions.Push(new Expansion(depth, outer, accepted));
                    token = child;
                    index++;
                }

                // The damaged element must see the lexer error before its outdent.
                // Recovery resumes in statement mode, so supply the missing closing bracket.
                if (token is ErrorToken && interpolationDepth > 0)
                {
                    yield return token;
                    SourceSpan error = token.SourceSpan;
                    token = new EndTagInterpolationToken { SourceSpan = new(error.Document, error.End, error.End) };
                }

                // A newline alone cannot close a block. The next statement may continue
                // an inline conditional or loop, or an indent may start its physical body.
                if
                (
                    token is OutdentToken or EosToken or EndTagInterpolationToken ||
                    (previous is LayoutToken && token is not LayoutToken)
                )
                    while (expansions is { Count: > 0 } && expansions.Peek().Depth == depth)
                    {
                        Expansion expansion = expansions.Pop();
                        BranchKind branch = ConditionalNode.GetBranchKind(token);
                        if ((expansion.Accepted & branch) is not 0)
                        {
                            // After a terminal else, only unclaimed branches stay here for recovery.
                            if (branch is BranchKind.Else)
                                expansion = expansion with { Accepted = expansion.Accepted & ~expansion.Outer };

                            expansions.Push(expansion);
                            break;
                        }

                        SourceSpan boundary = token.SourceSpan;
                        yield return new OutdentToken
                        {
                            SourceSpan = new(boundary.Document, boundary.Start, boundary.Start),
                            Width = width
                        };
                    }

                switch (token)
                {
                    case IndentToken indent:
                        layoutDepth++;
                        width = indent.Width;
                        break;

                    case OutdentToken outdent:
                        layoutDepth--;
                        width = outdent.Width;
                        break;

                    case StartTagInterpolationToken:
                        interpolationDepth++;
                        break;

                    case EndTagInterpolationToken:
                        interpolationDepth--;
                        break;
                }

                previous = token;
                yield return token;
            }

            static BranchKind Alternatives(Token? owner) => owner switch
            {
                ConditionToken or ElseIfToken => ConditionalNode.Alternatives,
                EachToken => EachNode.Alternatives,
                _ => BranchKind.None
            };
        }
    }
}
