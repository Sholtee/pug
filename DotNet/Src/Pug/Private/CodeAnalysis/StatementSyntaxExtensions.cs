/********************************************************************************
* StatementSyntaxExtensions.cs                                                  *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.CodeAnalysis
{
    /// <summary>
    /// Provides <see cref="StatementSyntax"/> extensions for validating C# statements embedded in templates.
    /// </summary>
    internal static class StatementSyntaxExtensions
    {
        private static bool TryFindEscapingJump(SyntaxNode node, bool canBreak, bool canContinue, out SyntaxToken keyword)
        {
            keyword = default;
            switch (node)
            {
                // A jump inside a local function or lambda cannot target the enclosing statement.
                case LocalFunctionStatementSyntax or LocalDeclarationStatementSyntax or ExpressionStatementSyntax or ExpressionSyntax:
                    return false;

                // A named goto can reach a label in another snippet. Both goto case and goto default
                // can target the switch generated for a Pug case. Either path can skip closing tags.
                // Reject all three forms, even for local targets, to avoid resolving labels
                // across statements and tracking which switch each jump targets.
                case GotoStatementSyntax @goto:
                    keyword = @goto.GotoKeyword;
                    return true;

                case ReturnStatementSyntax @return:
                    keyword = @return.ReturnKeyword;
                    return true;

                case BreakStatementSyntax @break when !canBreak:
                    keyword = @break.BreakKeyword;
                    return true;

                case ContinueStatementSyntax @continue when !canContinue:
                    keyword = @continue.ContinueKeyword;
                    return true;

                case ForStatementSyntax or CommonForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax:
                    canBreak = true;
                    canContinue = true;
                    break;

                case SwitchStatementSyntax:
                    canBreak = true;
                    break;
            }

            foreach (SyntaxNode child in node.ChildNodes())
                if (TryFindEscapingJump(child, canBreak, canContinue, out keyword))
                    return true;

            return false;
        }

        extension(StatementSyntax statement)
        {
            /// <summary>
            /// Finds the first goto or the first break, continue or return that would leave the unbuffered code.
            /// </summary>
            public bool TryFindEscapingJump(out SyntaxToken keyword) =>
                TryFindEscapingJump(statement, canBreak: false, canContinue: false, out keyword);
        }
    }
}
