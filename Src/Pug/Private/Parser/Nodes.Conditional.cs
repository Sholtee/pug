/********************************************************************************
* Nodes.Conditional.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Represents one branch of a conditional chain.
    /// </summary>
    internal sealed record ConditionalBranch(SourceSpan Source, CSharpSyntax<ExpressionSyntax>? Condition, bool IsNegated, Block Body);

    /// <summary>
    /// Represents a complete <c>if</c>/<c>else if</c>/<c>else</c> chain.
    /// </summary>
    internal sealed record ConditionalNode(SourceSpan Source, IReadOnlyList<ConditionalBranch> Branches) : Node(Source)
    {
        #region Private
        private static ConditionalNode ParseCore(Parser parser)
        {
            ConditionToken token = parser.Consume<ConditionToken>();
            List<ConditionalBranch> branches =
            [
                new ConditionalBranch
                (
                    token.SourceSpan,
                    token.Expression,
                    IsNegated: token switch
                    {
                        IfToken => false,
                        UnlessToken => true
                    },
                    parser.ParseRequiredBody(token)
                )
            ];

            parser.SkipNewlines();

            while (parser.TryConsume(out ElseIfToken? elseIf))
            {
                branches.Add
                (
                    new ConditionalBranch
                    (
                        elseIf.SourceSpan,
                        elseIf.Expression,
                        false,
                        parser.ParseRequiredBody(elseIf)
                    )
                );

                parser.SkipNewlines();
            }

            if (parser.TryConsume(out ElseToken? @else))
            {
                branches.Add
                (
                    new ConditionalBranch
                    (
                        @else.SourceSpan,
                        null,
                        false,
                        parser.ParseRequiredBody(@else)
                    )
                );
            }

            return new ConditionalNode(token.SourceSpan, branches);
        }
        #endregion

        /// <summary>
        /// Identifies branches belonging to an abandoned conditional.
        /// </summary>
        public static bool IsDependentBranch(Token token) => token is ElseToken or ElseIfToken;

        /// <summary>
        /// Parses a conditional chain, recovering from failure at its opening token.
        /// </summary>
        /// <param name="parser">The parser positioned at the conditional construct.</param>
        /// <param name="result">The parsed conditional on success, or null after recovery.</param>
        /// <returns>Whether the conditional was parsed successfully.</returns>
        public static bool TryParse(Parser parser, [NotNullWhen(true)] out ConditionalNode? result) => parser.TryParseWithRecovery(ParseCore, IsDependentBranch, out result);
    }
}
