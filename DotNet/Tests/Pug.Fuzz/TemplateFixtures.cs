/********************************************************************************
* TemplateFixtures.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Frozen;
using System.IO;

using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Fuzz
{
    using CodeAnalysis;
    using Composition;

    /// <summary>
    /// Composes fuzz inputs against a startup snapshot of a target's published fixtures.
    /// </summary>
    internal sealed class TemplateFixtures
    {
        private readonly string _entryPath;

        private readonly FrozenDictionary<string, string> _sources;

        public TemplateFixtures(string target)
        {
            string directory = Path.GetFullPath
            (
                Environment.GetEnvironmentVariable($"PUG_FUZZ_{target.ToUpperInvariant()}_FIXTURES") ??
                Path.Combine(AppContext.BaseDirectory, "Corpus", target, "PugFiles")
            );

            _entryPath = Path.Combine(directory, "input");

            EnumerationOptions options = new()
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = false
            };

            // Snapshot trusted fixtures once. Mutated paths are used only as lookup keys.
            _sources = Directory
                .EnumerateFiles(directory, "*.pug", options)
                .ToFrozenDictionary
                (
                    file => file,
                    File.ReadAllText,
                    OperatingSystem.IsWindows()
                        ? StringComparer.OrdinalIgnoreCase
                        : StringComparer.Ordinal
                );
        }

        public TemplateCompositionContext CreateContext() => new
        (
            document => _sources.TryGetValue(document.FilePath!, out string? text)
                ? new StringReader(text)
                : throw new FileNotFoundException(),
            CSharpParseOptions.Latest
        );

        public ComposedTemplate Compose(string input, TemplateCompositionContext context, DiagnosticBag diagnostics)
        {
            // Instrumented Pug code can run only after SharpFuzz enters its input callback.
            TemplateReference entry = new
            (
                new SourceDocument("input", _entryPath)
            );
            using StringReader reader = new(input);
            return TemplateComposer.Compose
            (
                context,
                new CompositionRequest(entry, diagnostics, reader)
            );
        }
    }
}
