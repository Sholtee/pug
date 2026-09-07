/********************************************************************************
* Nodes.Conditional.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Represents one branch of a conditional chain.
    /// </summary>
    internal sealed record ConditionalBranch(SourceSpan Source, ExpressionSyntax? Condition, Block Body);

    /// <summary>
    /// Represents a complete <c>if</c>/<c>else if</c>/<c>else</c> chain.
    /// </summary>
    internal sealed record ConditionalNode(SourceSpan Source, IReadOnlyList<ConditionalBranch> Branches) : Node(Source)
    {
        /// <summary>
        /// Parses a conditional chain after its <c>if</c> token has been consumed.
        /// </summary>
        public static ConditionalNode Parse(Parser parser, IfToken token)
        {
            List<ConditionalBranch> branches =
            [
                new(token.SourceSpan, token.Expression, parser.ParseRequiredBody(token))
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
                        parser.ParseRequiredBody(@else)
                    )
                );
            }

            return new ConditionalNode(token.SourceSpan, branches);
        }
    }
}
