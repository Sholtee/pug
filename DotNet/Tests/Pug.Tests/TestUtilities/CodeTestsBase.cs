/********************************************************************************
* CodeTestsBase.cs                                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace Pug.TestUtilities
{
    using ASTLowerer;
    using Compilation;
    using Parser;

    internal abstract class CodeTestsBase(string fixtureDirectory)
    {
        private static readonly string s_generatorVersion = typeof(PugTemplateAttribute)
            .Assembly
            .GetName()
            .Version!
            .ToString();

        protected static CompilationUnitSyntax LowerDocument(Document document, LoweringRequest request, DependencyCollector? dependencyCollector = null, DocumentLowerer? lowerer = null)
        {
            lowerer ??= DocumentLowerer.Default;
            DiagnosticBag diagnostics = [];
            bool success = lowerer.TryLower(document, request, diagnostics, dependencyCollector, out CompilationUnitSyntax? unit);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(success, Is.True);
            Assert.That(unit, Is.Not.Null);
            return unit!;
        }

        protected void AssertCode(string fixture, IEnumerable<SyntaxNode> nodes, bool normalize = true, bool ignoreTrailingWhitespace = false)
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
#if NETFRAMEWORK
                    .Replace("{{PUG_VERSION}}", s_generatorVersion)
#else
                    .Replace("{{PUG_VERSION}}", s_generatorVersion, StringComparison.Ordinal)
#endif
                    .NormalizeLineEndings()
                    .TrimEnd('\n');

            if (ignoreTrailingWhitespace)
            {
                actual = TrimTrailingWhitespace(actual);
                expected = TrimTrailingWhitespace(expected);
            }

            Assert.That(actual, Is.EqualTo(expected));

            static string TrimTrailingWhitespace(string value) => string.Join
            (
                "\n",
                value.Split('\n').Select(static line => line.TrimEnd())
            );
        }
    }
}
