/********************************************************************************
* Nodes.Output.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Represents text rendered into the output from an expression.
    /// </summary>
    internal sealed record TextNode(SourceSpan Source, ExpressionSyntax Expression, bool MustEscape) : Node(Source)
    {
        /// <summary>
        /// Creates an escaped string-literal output node from a text token.
        /// </summary>
        public static TextNode Parse(TextToken token) => new
        (
            SourceSpan.From(token),
            SyntaxFactory.LiteralExpression
            (
                SyntaxKind.StringLiteralExpression,
                SyntaxFactory.Literal(token.Value)
            ),
            true
        );

        /// <summary>
        /// Creates a rendered-expression node.
        /// </summary>
        public static TextNode Parse(RenderedValueToken token) => new
        (
            SourceSpan.From(token),
            token.Expression,
            token.MustEscape
        );
    }

    /// <summary>
    /// Represents a PUG output statement such as piped text.
    /// </summary>
    internal sealed record OutputNode(SourceSpan Source, Block Content) : Node(Source)
    {
        /// <summary>
        /// Parses a piped output statement.
        /// </summary>
        public static OutputNode Parse(Parser parser, PipeToken token) => new
        (
            SourceSpan.From(token),
            parser.ParseTextContent(TextMode.Inline)
        );
    }
}
