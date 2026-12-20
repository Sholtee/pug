/********************************************************************************
* Nodes.Each.cs                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;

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
        CSharpSyntax<ParameterSyntax> Value,
        CSharpSyntax<ParameterSyntax>? Key,
        CSharpSyntax<ExpressionSyntax> Items,
        Block Body,
        Block? ElseBody
    ) : Node(Source)
    {
        #region Private
        private static EachNode ParseCore(Parser parser)
        {
            EachToken token = parser.Consume<EachToken>();
            Block
                body = parser.ParseRequiredBody(token),
                elseBody = null!;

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
        #endregion

        /// <summary>
        /// Parses an iteration, recovering from failure at its opening token.
        /// </summary>
        /// <param name="parser">The parser positioned at the each construct.</param>
        /// <param name="result">The parsed loop on success, or null after recovery.</param>
        /// <returns>Whether the loop was parsed successfully.</returns>
        public static bool TryParse(Parser parser, [NotNullWhen(true)] out EachNode? result) =>
            // Discard malformed else-if continuations too when abandoning the loop.
            parser.TryParseWithRecovery(ParseCore, static token => token is ElseToken or ElseIfToken, out result);
    }
}
