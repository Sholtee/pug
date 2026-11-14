/********************************************************************************
* TemplateComposer.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Coordinates source loading, inheritance, and includes into a complete token sequence and namespace list.
    /// </summary>
    /// <remarks>
    /// Referenced tokens and completed fragments share the source snapshot's lifetime.
    /// All referenced sources, including literal includes, must remain stable for that lifetime.
    /// Independent calls may share the composer with separate requests, diagnostic bags, and readers.
    /// The source factory must support concurrent calls and return independently owned readers.
    /// </remarks>
    internal sealed class TemplateComposer(Func<SourceDocument, TextReader> sourceFactory, CSharpParseOptions parseOptions)
    {
        private readonly TemplateCompositionCache _compositionCache = new();

        private readonly Lexer _lexer = new(parseOptions);

        /// <summary>
        /// Gets the immutable C# options shared by composition and compilation.
        /// </summary>
        public CSharpParseOptions ParseOptions => parseOptions;

        /// <summary>
        /// Gets the factory used by requests to open sources that must be read.
        /// </summary>
        public Func<SourceDocument, TextReader> SourceFactory => sourceFactory;

        /// <summary>
        /// Eagerly tokenizes a source at zero indentation and extracts its preamble.
        /// </summary>
        public bool TryTokenizeSource(CompositionRequest request, [NotNullWhen(true)] out TokenizedTemplate? template)
        {
            template = null;

            if (request.Directive is not null && _compositionCache.TryFindSource(request.Source, out TokenizedTemplate? cached))
            {
                request.Diagnostics.AddRange(cached.Diagnostics);
                template = cached;
                return true;
            }

            if (!request.TryOpenSource(SourceFactory, out SourceReader? reader))
                return false;

            using (reader)
            {
                TokenizedTemplate result = TokenizedTemplate.Create(reader, request.Diagnostics, _lexer, request.CancellationToken);

                // Lexer damage is structurally bounded. Invalid inheritance declarations are not:
                // never choose a parent or reinterpret the fragment after a composition error.
                if (!result.IsValid && result.Diagnostics.Any(static diagnostic => diagnostic is { Origin: DiagnosticOrigin.Composition, Severity: DiagnosticSeverity.Error }))
                    return false;

                if (request.Directive is not null && result.IsValid)
                    _compositionCache.StoreSource(request.Source, result);

                template = result;
                return true;
            }
        }

        /// <summary>
        /// Composes an include fragment or replays a cached subtree's diagnostics.
        /// </summary>
        public ComposedTemplate ComposeFragment(CompositionRequest request)
        {
            if (_compositionCache.TryFindFragment(request.Source, out ComposedTemplate? composedTemplate) && request.ReferenceValidator.CanReuseFragment(composedTemplate))
                request.Diagnostics.AddRange(composedTemplate.Diagnostics);
            else
            {
                // Cache only this fragment's subtree; caller dependencies can include ancestors and siblings.
                composedTemplate = Compose(request);

                if (composedTemplate.IsValid && composedTemplate.DeclaredDoctype is null)
                    _compositionCache.StoreFragment(request.Source, composedTemplate);
            }

            return composedTemplate;
        }

        /// <summary>
        /// Composes the requested source while caching referenced sources and completed fragments.
        /// </summary>
        /// <remarks>Factory-opened readers are closed and caller-supplied readers remain open, including on failure.</remarks>
        public ComposedTemplate Compose(CompositionRequest request)
        {
            SourceComposer composition = new(this, request);
            return composition.Compose();
        }
    }
}
