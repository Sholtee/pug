/********************************************************************************
* ParserTarget.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;

namespace Pug.Fuzz
{
    using Composition;
    using Parser;

    /// <summary>
    /// Exercises parser recovery and checks the document and diagnostic contracts for one input.
    /// </summary>
    internal static class ParserTarget
    {
        private static readonly TemplateFixtures s_fixtures = new("Parser");

        public static void Run(string input)
        {
            DiagnosticBag diagnostics = [];
            ComposedTemplate composition = s_fixtures.Compose
            (
                input,
                s_fixtures.CreateContext(),
                diagnostics
            );

            // Lexer errors still leave tokens for parser recovery. In "p: \np#a#b", the lexer
            // reports the missing child and the parser diagnoses the second ID.
            // Skip only unavailable streams, for example when a parent layout is missing.
            if (composition.Tokens is null)
                return;

            bool success = Parser.TryParse(composition, diagnostics, out Document? document);

            if (success != (document is not null))
                throw new InvalidOperationException
                (
                    success
                        ? "TryParse reported success without returning a document."
                        : "TryParse reported failure and returned a document."
                );

            if (success == diagnostics.Any(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error))
                throw new InvalidOperationException
                (
                    success
                        ? "TryParse reported success with an error diagnostic."
                        : "TryParse reported failure without an error diagnostic."
                );
        }
    }
}
