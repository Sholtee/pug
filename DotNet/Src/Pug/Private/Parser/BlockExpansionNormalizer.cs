/********************************************************************************
* BlockExpansionNormalizer.cs                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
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
        #region Private
        [Flags]
        private enum BranchKind
        {
            None = 0,
            Else = 1 << 0,
            ElseIf = 1 << 1,
            CaseSection = 1 << 2,
            Conditional = Else | ElseIf
        }

        /// <summary>
        /// Tracks the alternatives this inline child can keep and those available to enclosing statements.
        /// </summary>
        private readonly record struct Expansion(int Depth, BranchKind Outer, BranchKind Accepted)
        {
            private static BranchKind Alternatives(Token? owner) => owner switch
            {
                ConditionToken or ElseIfToken => BranchKind.Conditional,
                EachToken => BranchKind.Else,
                _ => BranchKind.None
            };

            /// <summary>
            /// Inherits enclosing alternatives only within the same physical block and interpolation.
            /// </summary>
            public static Expansion Open(Stack<Expansion> expansions, int depth, Token? owner, Token child)
            {
                BranchKind outer = Alternatives(owner);
                if (expansions.Count > 0 && expansions.Peek().Depth == depth)
                    outer |= expansions.Peek().Outer;

                // A lexer error can hide a branch owner. Keep unclaimed alternatives beside
                // the damaged child so recovery skips them without hiding an outer branch.
                BranchKind accepted = Alternatives(child);
                if (accepted is not BranchKind.None || child is ErrorToken)
                    accepted |= BranchKind.Conditional & ~outer;
                if (child is ErrorToken)
                    accepted |= BranchKind.CaseSection;

                return new Expansion(depth, outer, accepted);
            }

            /// <summary>
            /// Keeps a dependent branch inside this expansion, returning the remaining alternatives.
            /// </summary>
            public bool TryContinue(BranchKind branch, out Expansion continuation)
            {
                if ((Accepted & branch) is BranchKind.None)
                {
                    continuation = default;
                    return false;
                }

                // After a terminal else, only unclaimed branches stay here for recovery.
                continuation = branch is BranchKind.Else
                    ? this with { Accepted = Accepted & ~Outer }
                    : this;
                return true;
            }
        }
        #endregion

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
            Stack<int>? caseDepths = null;
            Token? previous = null;
            bool afterCase = false;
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
                    expansions.Push
                    (
                        Expansion.Open(expansions, depth, previous, child)
                    );

                    // Synthetic layout changes the parser's depth, leaving the source width intact.
                    yield return new IndentToken { SourceSpan = token.SourceSpan, Width = width };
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

                if
                (
                    expansions is { Count: > 0 } &&
                    // A newline alone cannot close a block. The following statement may continue an
                    // inline conditional or loop, or an indent may start its physical body.
                    (
                        token is OutdentToken or EosToken or EndTagInterpolationToken ||
                        (previous is LayoutToken && token is not LayoutToken)
                    )
                )
                {
                    BranchKind branch = token switch
                    {
                        ElseToken => BranchKind.Else,
                        ElseIfToken => BranchKind.ElseIf,
                        // A real section list takes precedence over a malformed inline case.
                        _ when CaseNode.IsDependentSection(token) && (caseDepths is not { Count: > 0 } || caseDepths.Peek() != depth) => BranchKind.CaseSection,
                        _ => BranchKind.None
                    };

                    while (expansions.Count > 0 && expansions.Peek().Depth == depth)
                    {
                        Expansion expansion = expansions.Pop();

                        // Only a missing indent lets an inline case keep same-depth sections for recovery.
                        if (afterCase && branch is BranchKind.CaseSection)
                            expansion = expansion with { Accepted = branch };

                        if (expansion.TryContinue(branch, out Expansion continuation))
                        {
                            expansions.Push(continuation);
                            break;
                        }

                        SourceSpan boundary = token.SourceSpan;
                        yield return new OutdentToken
                        {
                            SourceSpan = new(boundary.Document, boundary.Start, boundary.Start),
                            Width = width
                        };
                    }
                }

                switch (token)
                {
                    case IndentToken indent:
                        layoutDepth++;
                        width = indent.Width;
                        if (afterCase)
                        {
                            caseDepths ??= [];
                            caseDepths.Push(layoutDepth);
                        }
                        break;

                    case OutdentToken outdent:
                        if (caseDepths is { Count: > 0 } && caseDepths.Peek() == layoutDepth)
                            caseDepths.Pop();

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

                // Blank lines may separate a case from the indent opening its section list.
                if (token is not NewlineToken)
                    afterCase = token is CaseToken;
                previous = token;
                yield return token;
            }
        }
    }
}
