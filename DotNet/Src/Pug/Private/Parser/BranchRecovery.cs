/********************************************************************************
* BranchRecovery.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Decides which <c>else</c> and <c>else if</c> branches to skip after a conditional or loop fails to parse.
    /// </summary>
    internal sealed class BranchRecovery
    {
        #region Private
        [Flags]
        private enum Branches
        {
            None = 0,
            Else = 1 << 0,
            ElseIf = 1 << 1
        }

        // Pending holds the branches the current construct can still accept. Outer combines
        // the branches still available to enclosing constructs at the same indentation depth.
        private (int Depth, Branches Outer, Branches Pending) _scope;

        /// <summary>
        /// Returns <see langword="true"/> to skip the branch with the failed construct,
        /// or <see langword="false"/> to let the parser resume at this token.
        /// </summary>
        private bool SkipBranch(Token token)
        {
            // Removing Pending from Outer leaves only branches that recovery must
            // preserve for an enclosing construct.
            //
            //   if ready: each (int item) in items
            //   else if loading: p Loading
            //
            // The loop is missing its body. Recovery would skip a plain else with the loop,
            // but only the outer if can accept the else if, so recovery stops there.
            Branches outerOnly = _scope.Outer & ~_scope.Pending;
            switch (token)
            {
                case ElseToken:
                    // Decide this branch using the flags captured before closing the chain.
                    // For "if outer: if inner" with no inner body, recovery skips the first else
                    // and leaves a second else for the outer if.
                    _scope.Pending = Branches.None;
                    return (outerOnly & Branches.Else) is 0;

                case ElseIfToken:
                    // The chain stays open for another else if or a final else.
                    return (outerOnly & Branches.ElseIf) is 0;

                default:
                    return false;
            }
        }
        #endregion

        /// <summary>
        /// Parses an <c>if</c>, <c>unless</c>, or <c>each</c> with its own recovery scope.
        /// </summary>
        public static bool TryParse<T>(Parser parser, Func<Parser, T> parse, [NotNullWhen(true)] out T? result) where T : class
        {
            BranchRecovery state = parser.GetOrCreateState<BranchRecovery>();
            (int Depth, Branches Outer, Branches Pending) parent = state._scope;

            // Inline ':' expansions share a depth, so any enclosing chain at that depth
            // may still claim a branch. In an indented body, recovery stops at the outdent.
            state._scope =
            (
                parser.Depth,
                parent.Depth == parser.Depth ? parent.Outer | parent.Pending : Branches.None,
                parser.Current is EachToken ? Branches.Else : Branches.Else | Branches.ElseIf
            );

            try
            {
                // The parser consults SkipBranch only after a parse error.
                return parser.TryParseWithRecovery(parse, state.SkipBranch, out result);
            }
            finally
            {
                // Nested calls share one state per parser. Restore the caller's scope even on failure.
                state._scope = parent;
            }
        }

        /// <summary>
        /// Parses the body of the final <c>else</c> branch.
        /// </summary>
        public static Block ParseElseBody(Parser parser, ElseToken token)
        {
            // Close the chain first so recovery inside the body cannot assign it another branch.
            parser.GetOrCreateState<BranchRecovery>()._scope.Pending = Branches.None;
            return parser.ParseRequiredBody(token);
        }
    }
}
