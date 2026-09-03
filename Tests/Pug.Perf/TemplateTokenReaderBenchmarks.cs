/********************************************************************************
* TemplateTokenReaderBenchmarks.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

using BenchmarkDotNet.Attributes;

namespace Pug.Perf
{
    using Composition;
    using Lexer;

    [MemoryDiagnoser]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class TemplateTokenReaderBenchmarks
    {
        #region Private
        private sealed class InMemoryTemplateSourceResolver(params IEnumerable<string> resources) : ITemplateSourceResolver
        {
#pragma warning disable CA1859
            private readonly IReadOnlyDictionary<string, string> _resources = resources.ToDictionary(x => x, LoadSource, StringComparer.Ordinal);
#pragma warning restore CA1859

            private static string LoadSource(string fileName)
            {
                using Stream resource = typeof(TemplateTokenReaderBenchmarks).Assembly.GetManifestResourceStream($"Pug.Perf.PugFiles.{fileName}")!;
                using StreamReader reader = new(resource);

                return reader.ReadToEnd();
            }

            private ResolvedTemplateSource Resolve(string reference, string? referringFilePath)
            {
                string filePath = Path.GetFullPath
                (
                    Path.IsPathRooted(reference) || referringFilePath is null
                        ? reference
                        : Path.Combine(Path.GetDirectoryName(referringFilePath)!, reference)
                );

#pragma warning disable CA2000 // Ownership is transferred to the returned ResolvedTemplateSource.
                SourceReader reader = new
                (
                    new StringReader(_resources[Path.GetFileName(filePath)]),
                    new SourceDocument(Path.GetFileName(filePath), filePath)
                );
#pragma warning restore CA2000

                return new ResolvedTemplateSource(new TemplateSourceIdentity(filePath), reader);
            }

            public ResolvedTemplateSource Resolve(string reference) => Resolve(reference, referringFilePath: null);

            public ResolvedTemplateSource Resolve(string reference, SourceDocument? referringDocument) => Resolve(reference, referringDocument?.FilePath);
        }

        private InMemoryTemplateSourceResolver _sourceResolver = null!;
        #endregion

        [GlobalSetup]
        public void Setup() => _sourceResolver = new InMemoryTemplateSourceResolver
        (
            "Mixed.Child.pug",
            "Mixed.Entry.pug",
            "Mixed.Layout.pug"
        );

        [Benchmark]
        public int ReadMixedTemplate()
        {
            using TemplateTokenReader reader = new("Mixed.Entry.pug", _sourceResolver);
            int tokenCount = 0;

            while (reader.MoveNext())
                tokenCount++;

            return tokenCount;
        }
    }
}
