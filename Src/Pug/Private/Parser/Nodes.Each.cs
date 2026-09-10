/********************************************************************************
* Nodes.Each.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Represents an <c>each</c> loop and its optional empty-source body.
    /// </summary>
    internal sealed record EachNode
    (
        SourceSpan Source,
        VariableDeclarationSyntax Value,
        VariableDeclarationSyntax? Key,
        CSharpSyntax<ExpressionSyntax> Items,
        Block Body,
        Block? ElseBody
    ) : Node(Source)
    {
        /// <summary>
        /// Parses an <c>each</c> loop after its introducing token has been consumed.
        /// </summary>
        public static EachNode Parse(Parser parser, EachToken token)
        {
            Block body = parser.ParseRequiredBody(token);
            Block? elseBody = null;

            parser.SkipNewlines();

            if (parser.TryConsume(out ElseToken? @else))
                elseBody = parser.ParseRequiredBody(@else);

            return new EachNode
            (
                token.SourceSpan,
                token.Value,
                token.Key,
                token.Expression,
                body,
                elseBody
            );
        }
    }
}
