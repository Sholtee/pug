/********************************************************************************
* ConditionalLowerer.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using Parser;

    /// <summary>
    /// Lowers complete conditional chains.
    /// </summary>
    internal sealed class ConditionalLowerer : SyntaxLowererBase, ILoweringRuleRegistrar
    {
        private void Lower(ConditionalNode node, LoweringContext context, IList<StatementSyntax> output)
        {
            ElseClauseSyntax? alternative = null;
            IfStatementSyntax? conditional = null;

            // Iterate backward because a Roslyn if node must be created with its complete else clause already attached
            for (int branchIndex = node.Branches.Count - 1; branchIndex >= 0; branchIndex--)
            {
                ConditionalBranch branch = node.Branches[branchIndex];
                BlockSyntax body = context.LowerAsBlock(branch.Body);

                if (branch.Condition is null)
                {
                    alternative = ElseClause(body);
                    continue;
                }

                conditional = IfStatement(branch.Condition, body, alternative);
                alternative = ElseClause(conditional);
            }

            output.Add(conditional!);
        }

        /// <inheritdoc/>
        public LoweringRuleSet Register(LoweringRuleSet rules) => rules.Register<ConditionalNode>(Lower);
    }
}
