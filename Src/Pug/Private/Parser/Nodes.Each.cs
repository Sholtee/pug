/********************************************************************************
* Nodes.Each.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>each</c> loop and its optional empty-source body.
    /// </summary>
    internal sealed record PugEachNode
    (
        PugSourceSpan Source,
        VariableDeclarationSyntax Value,
        VariableDeclarationSyntax? Key,
        ExpressionSyntax Items,
        PugBlock Body,
        PugBlock? ElseBody
    ) : PugNode(Source)
    {
        /// <summary>
        /// Parses an <c>each</c> loop after its introducing token has been consumed.
        /// </summary>
        public static PugEachNode Parse(PugParser parser, EachToken token)
        {
            PugBlock body = parser.ParseRequiredBody(token);
            PugBlock? elseBody = null;

            parser.SkipNewlines();

            if (parser.TryConsume(out ElseToken @else))
                elseBody = parser.ParseRequiredBody(@else);

            return new PugEachNode
            (
                PugSourceSpan.From(token),
                token.Value,
                token.Key,
                token.Expression,
                body,
                elseBody
            );
        }
    }
}
