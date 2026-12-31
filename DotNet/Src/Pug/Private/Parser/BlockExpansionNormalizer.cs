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
            SilentComment = 1 << 3,
            Conditional = Else | ElseIf,
            CaseBody = CaseSection | SilentComment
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
        /// Streams the composed tokens, replacing each colon that introduces an inline body
        /// with an indent and inserting an outdent before the first token outside that body.
        /// </summary>
        /// <example>
        /// A newline alone does not close an inline body. Here <c>p</c> has an indented child
        /// of its own, so the body of <c>section</c> stays open until <c>footer</c>.
        /// <code>
        /// Source              Equivalent nesting
        /// section: p          section
        ///   i                   p
        /// footer                  i
        ///                     footer
        /// </code>
        /// A branch belongs to the nearest statement that can take it. The first <c>else</c>
        /// goes to <c>each</c> and the second to <c>if</c>. Replacing the first <c>else</c>
        /// with <c>else if</c> would close both inline bodies since <c>each</c> only takes <c>else</c>.
        /// <code>
        /// Source                                  Equivalent nesting
        /// if show: each (int n) in xs: p Item     if show
        /// else: p Empty                             each (int n) in xs
        /// else: p Hidden                              p Item
        ///                                           else
        ///                                             p Empty
        ///                                         else
        ///                                           p Hidden
        /// </code>
        /// </example>
        /// <remarks>
        /// <para>
        /// In <c>div: p #[strong: em] tail</c>, <c>]</c> closes only the body of <c>strong</c>.
        /// The text <c>tail</c> still belongs to <c>p</c>. If the lexer reports an error inside
        /// the interpolation, the parser sees the error before the synthetic closing bracket.
        /// </para>
        /// <para>
        /// Recovery keeps unclaimed branches with a damaged child. After <c>div: each bad</c>,
        /// a following <c>else</c> stays inside <c>div</c>. After <c>if a: each bad</c>, the
        /// same <c>else</c> belongs to <c>if a</c>. Similarly, if <c>if a: case 0</c> lacks
        /// an indent, recovery can skip its <c>when</c> and <c>default</c> labels together
        /// without skipping the outer <c>else</c>.
        /// </para>
        /// <para>
        /// The indent spans the colon. The outdent has a zero-width span at the start of the next
        /// token, which may be the end of input. Both keep the source indentation width. A colon
        /// followed by layout or end of input stays in the stream so the parser can diagnose
        /// the missing child.
        /// </para>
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
                // In "if a: if b: p" both colons open at the same source depth.
                // Only physical indentation and tag interpolation change that depth.
                Token token = source[index];
                int depth = layoutDepth + interpolationDepth;

                if
                (
                    token is ColonToken &&
                    index + 1 < source.Count &&
                    source[index + 1] is Token child and not (LayoutToken or EosToken)
                )
                {
                    // The first colon makes "if b" the child of "if a". At the second
                    // colon, "if b" becomes the owner and "p" is its child.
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

                // For an unfinished "p #[strong: em", emit the error inside strong's body.
                // Processing the synthetic ']' below puts the outdent between the error and ']'.
                if (token is ErrorToken && interpolationDepth > 0)
                {
                    yield return token;
                    SourceSpan error = token.SourceSpan;
                    token = new EndTagInterpolationToken
                    {
                        SourceSpan = new SourceSpan(error.Document, error.End, error.End)
                    };
                }

                // Wait for the next statement or a closing boundary. After "section: p",
                // an indented "i" belongs to p, while a sibling "footer" ends the expansion.
                if
                (
                    expansions?.Count > 0 &&
                    (
                        token is OutdentToken or EosToken or EndTagInterpolationToken ||
                        (previous is LayoutToken && token is not LayoutToken)
                    )
                )
                {
                    bool atCaseDepth = caseDepths?.Count > 0 && caseDepths.Peek() == depth;

                    BranchKind branch = token switch
                    {
                        ElseToken => BranchKind.Else,
                        ElseIfToken => BranchKind.ElseIf,
                        // A silent comment can keep an inline conditional open, even inside a case section.
                        CommentToken { IsRendered: false } => atCaseDepth
                            ? BranchKind.Conditional
                            : BranchKind.Conditional | BranchKind.SilentComment,
                        // The enclosing case owns its labels even after a broken inline case.
                        _ when atCaseDepth => BranchKind.None,
                        _ when CaseNode.IsDependentSection(token) => BranchKind.CaseSection,
                        _ => BranchKind.None
                    };

                    // Work from the inside out. After "if a: if b: p", the first else
                    // closes the body containing p, then stops at the one containing "if b".
                    while (expansions.Count > 0 && expansions.Peek().Depth == depth)
                    {
                        Expansion expansion = expansions.Pop();

                        // After "if a: case 0" with no indent, keep the labels and silent
                        // comments together so recovery stops before the outer else.
                        if (afterCase && (branch & BranchKind.CaseBody) is not BranchKind.None)
                            expansion = expansion with { Accepted = BranchKind.CaseBody };

                        if (expansion.TryContinue(branch, out Expansion continuation))
                        {
                            // An "else if" lets "if b" take another branch. Once "if b"
                            // takes an else, the next else must reach "if a".
                            expansions.Push(continuation);
                            break;
                        }

                        SourceSpan boundary = token.SourceSpan;
                        yield return new OutdentToken
                        {
                            SourceSpan = new SourceSpan(boundary.Document, boundary.Start, boundary.Start),
                            Width = width
                        };
                    }
                }

                // Update depth only after closing expansions. In "div: p #[strong: em] tail",
                // ']' closes strong's body at depth 1 and leaves div's body open at depth 0.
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
                        if (caseDepths?.Count > 0 && caseDepths.Peek() == layoutDepth)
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
