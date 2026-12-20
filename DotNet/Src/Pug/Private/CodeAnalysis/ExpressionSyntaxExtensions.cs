/********************************************************************************
* ExpressionSyntaxExtensions.cs                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.CodeAnalysis
{
    /// <summary>
    /// Extends <see cref="ExpressionSyntax"/> to build C# expressions for template renderers and catalogs.
    /// </summary>
    internal static class ExpressionSyntaxExtensions
    {
        extension(ExpressionSyntax expression)
        {
            public MemberAccessExpressionSyntax AccessMember(SimpleNameSyntax member) => MemberAccessExpression
            (
                SyntaxKind.SimpleMemberAccessExpression,
                expression,
                member
            );

            public MemberAccessExpressionSyntax AccessMember(string member) => expression.AccessMember
            (
                IdentifierName(member)
            );
        }
    }
}
