/********************************************************************************
* CodeTestsBase.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.TestUtilities
{
    internal abstract class CodeTestsBase(string fixtureDirectory)
    {
        protected void AssertCode(string fixture, IEnumerable<SyntaxNode> nodes, bool normalize = true)
        {
            string
                actual = string.Join
                (
                    "\n",
                    nodes.Select(node => (normalize ? node.NormalizeWhitespace() : node).ToFullString().NormalizeLineEndings())
                ),
                expected = File
                    .ReadAllText
                    (
                        Path.Combine(Environment.CurrentDirectory, fixtureDirectory, "CSharpFiles", $"{fixture}.txt")
                    )
                    .NormalizeLineEndings()
                    .TrimEnd('\n');

            Assert.That(actual, Is.EqualTo(expected));
        }
    }
}
