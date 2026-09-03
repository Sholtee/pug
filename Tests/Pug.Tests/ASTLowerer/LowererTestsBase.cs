/********************************************************************************
* LowererTestsBase.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.ASTLowerer.Tests
{
    using Parser;
    using TestUtilities;

    internal abstract class LowererTestsBase(): CodeTestsBase("ASTLowerer")
    {
        protected static LoweringContext CreateContext(LoweringRuleSet rules) => new
        (
            rules,
            LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug"),
            null
        );

        protected static List<StatementSyntax> Lower(Node node, LoweringRuleSet? rules = null)
        {
            rules ??= LoweringRuleSet.CreateDefault();

            List<StatementSyntax> output = [];
            rules.Lower(node, CreateContext(rules), output);
            return output;
        }

        protected static List<StatementSyntax> Lower(Block block, LoweringRuleSet? rules = null)
        {
            rules ??= LoweringRuleSet.CreateDefault();

            List<StatementSyntax> output = [];
            CreateContext(rules).Lower(block, output);
            return output;
        }
    }
}
