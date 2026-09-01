/********************************************************************************
* LowererTestsBase.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Parser;
    using TestUtilities;

    internal abstract class LowererTestsBase
    {
        protected static LoweringContext CreateContext(LoweringRuleSet rules) => new
        (
            rules,
            LoweringRequest.CreateForSourceGeneration(IdentifierName("PageData"), "Pug.Tests.PageTemplate"),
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

        protected static void AssertCode(string fixture, IEnumerable<SyntaxNode> nodes)
        {
            string
                actual = string.Join
                (
                    "\n",
                    nodes.Select(static node => node.NormalizeWhitespace().ToFullString().NormalizeLineEndings())
                ),
                expected = File
                    .ReadAllText
                    (
                        Path.Combine(Environment.CurrentDirectory, "ASTLowerer", "CSharpFiles", $"{fixture}.txt")
                    )
                    .NormalizeLineEndings()
                    .TrimEnd('\n');

            Assert.That(actual, Is.EqualTo(expected));
        }
    }
}
