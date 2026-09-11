/********************************************************************************
* LowererTestsBase.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.ASTLowerer.Tests
{
    using Lexer;
    using Parser;
    using TestUtilities;

    internal abstract class LowererTestsBase() : CodeTestsBase("ASTLowerer")
    {
        protected static CSharpSyntax<ExpressionSyntax> CSharp(ExpressionSyntax syntax) => new(syntax, null);

        protected static CSharpSyntax<StatementSyntax> CSharp(StatementSyntax syntax) => new(syntax, null);

        protected static IReadOnlyList<CSharpSyntax<StatementSyntax>> CSharp(SyntaxList<StatementSyntax> syntax) => [.. syntax.Select(CSharp)];

        protected static LoweringContext CreateContext(LoweringRuleSet rules) => new
        (
            rules,
            LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug"),
            null,
            DocumentMode.NonTerse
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
