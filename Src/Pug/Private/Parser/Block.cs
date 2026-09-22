/********************************************************************************
* Block.cs                                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;


namespace Pug.Parser
{
    /// <summary>
    /// Represents an ordered block of PUG nodes.
    /// </summary>
    internal sealed record Block(params IReadOnlyList<Node> Nodes)
    {
        /// <summary>
        /// Gets an empty block.
        /// </summary>
        public static Block Empty { get; } = new();

        /// <summary>
        /// Gets whether the block contains a node other than whitespace-only literal text.
        /// </summary>
        public bool HasMeaningfulContent { get; } = Nodes.Any
        (
            static node =>
                node is not TextNode text ||
                text.Expression.Syntax is not LiteralExpressionSyntax literal ||
                literal.Kind() is not SyntaxKind.StringLiteralExpression ||
                !string.IsNullOrWhiteSpace(literal.Token.ValueText)
        );
    }
}
