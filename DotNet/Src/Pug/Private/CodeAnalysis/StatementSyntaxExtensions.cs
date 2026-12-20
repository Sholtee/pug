/********************************************************************************
* StatementSyntaxExtensions.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.CodeAnalysis
{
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
            /// Finds the first break, continue or return that would transfer control outside this statement.
            /// </summary>
            public bool TryFindEscapingJump(out SyntaxToken keyword) =>
                TryFindEscapingJump(statement, canBreak: false, canContinue: false, out keyword);
        }
    }
}
