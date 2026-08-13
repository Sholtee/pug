/********************************************************************************
* Nodes.Conditional.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    /// <summary>
    /// Represents one branch of a conditional chain.
    /// </summary>
    internal sealed record PugConditionalBranch(PugSourceSpan Source, ExpressionSyntax? Condition, PugBlock Body);

    /// <summary>
    /// Represents a complete <c>if</c>/<c>else if</c>/<c>else</c> chain.
    /// </summary>
    internal sealed record PugConditionalNode(PugSourceSpan Source, IReadOnlyList<PugConditionalBranch> Branches) : PugNode(Source)
    {
        /// <summary>
        /// Parses a conditional chain after its <c>if</c> token has been consumed.
        /// </summary>
        public static PugConditionalNode Parse(PugParser parser, IfToken token)
        {
            List<PugConditionalBranch> branches =
            [
                new(PugSourceSpan.From(token), token.Expression, parser.ParseRequiredBody(token))
            ];

            parser.SkipNewlines();

            while (parser.TryConsume(out ElseIfToken elseIf))
            {
                branches.Add
                (
                    new PugConditionalBranch
                    (
                        PugSourceSpan.From(elseIf),
                        elseIf.Expression,
                        parser.ParseRequiredBody(elseIf)
                    )
                );

                parser.SkipNewlines();
            }

            if (parser.TryConsume(out ElseToken @else))
            {
                branches.Add
                (
                    new PugConditionalBranch
                    (
                        PugSourceSpan.From(@else),
                        null,
                        parser.ParseRequiredBody(@else)
                    )
                );
            }

            return new PugConditionalNode(PugSourceSpan.From(token), branches);
        }
    }
}
