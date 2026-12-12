/********************************************************************************
* CompositionTarget.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

namespace Pug.Fuzz
{
    using Composition;
    using Lexer;

    /// <summary>
    /// Compares the first composition of a fixture-backed template with a second pass using its cache.
    /// </summary>
    internal static class CompositionTarget
    {
        private static readonly TemplateFixtures s_fixtures = new("Composition");

        private static string? Body(ComposedTemplate template) =>
            template.Tokens is { } tokens ? TokenWriter.Stringify(tokens) : null;

        private static IEnumerable<string> Imports(ComposedTemplate template) =>
            template.Usings.Select(static name => name.ToString());

        public static void Run(string input)
        {
            TemplateCompositionContext context = s_fixtures.CreateContext();
            ComposedTemplate
                first = s_fixtures.Compose(input, context, []),
                cached = s_fixtures.Compose(input, context, []);

            if (Body(first) != Body(cached))
                throw new InvalidOperationException("Cached composition produced a different template body.");

            if (first.DeclaredDoctype != cached.DeclaredDoctype)
                throw new InvalidOperationException("Cached composition produced a different declared doctype.");

            if (!first.Diagnostics.SequenceEqual(cached.Diagnostics))
                throw new InvalidOperationException("Cached composition produced a different sequence of diagnostics.");

            HashSet<TemplateReference> dependencies = new(first.Dependencies);
            if (!dependencies.SetEquals(cached.Dependencies))
                throw new InvalidOperationException("Cached composition produced a different dependency set.");

            HashSet<string> imports = new
            (
                Imports(first),
                StringComparer.Ordinal
            );
            if (!imports.SetEquals(Imports(cached)))
                throw new InvalidOperationException("Cached composition produced a different set of imports.");
        }
    }
}
