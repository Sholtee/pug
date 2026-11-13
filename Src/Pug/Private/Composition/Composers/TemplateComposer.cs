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
        #region Private
        private readonly TemplateCompositionCache _compositionCache = new();

        private readonly Lexer _lexer = new(parseOptions);

        /// <summary>
        /// Composes a resolved source with its own diagnostics checkpoint and dependency set.
        /// </summary>
        private ComposedTemplate ComposeSource(CompositionRequest request, TemplateReference source)
        {
            SourceComposer composition = new(this, request);
            return composition.Compose(source);
        }
        #endregion

        /// <summary>
        /// Gets the immutable C# options shared by composition and compilation.
        /// </summary>
        public CSharpParseOptions ParseOptions => parseOptions;

        /// <summary>
        /// Opens a resolved source and transfers ownership of the returned reader to the caller.
        /// </summary>
        /// <remarks>Disposing the returned reader also closes the factory's reader.</remarks>
        public bool TryOpenSource(CompositionRequest request, TemplateReference source, [NotNullWhen(true)] out SourceReader? reader)
        {
            try
            {
                reader = new SourceReader(sourceFactory(source.Document!), source.Document);
                return true;
            }
            // The factory may capture a cancellation token even though its signature has none.
            // Propagate cancellation instead of reporting it as a source resolution failure.
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                request.ReportSourceResolutionFailure(source.Document);
                reader = null;
                return false;
            }
        }

        /// <summary>
        /// Eagerly tokenizes a source at zero indentation and extracts its preamble.
        /// </summary>
        public bool TryTokenizeSource(CompositionRequest request, TemplateReference source, [NotNullWhen(true)] out TokenizedTemplate? template)
        {
            template = null;

            if (request.Reference is not null && _compositionCache.TryFindSource(source, out TokenizedTemplate? cached))
            {
                request.Diagnostics.AddRange(cached.Diagnostics);
                template = cached;
                return true;
            }

            SourceReader? reader;
            if (request.SourceReader is null)
            {
                if (!TryOpenSource(request, source, out reader))
                    return false;
            }
            else
                reader = new SourceReader(request.SourceReader, source.Document, leaveOpen: true);

            using (reader)
            {
                TokenizedTemplate result = TokenizedTemplate.Create(reader, request.Diagnostics, _lexer, request.CancellationToken);

                // Lexer damage is structurally bounded. Invalid inheritance declarations are not:
                // never choose a parent or reinterpret the fragment after a composition error.
                if (!result.IsValid && result.Diagnostics.Any(static diagnostic => diagnostic is { Origin: DiagnosticOrigin.Composition, Severity: DiagnosticSeverity.Error }))
                    return false;

                if (request.Reference is not null && result.IsValid)
                    _compositionCache.StoreSource(source, result);

                template = result;
                return true;
            }
        }

        /// <summary>
        /// Composes an include fragment or replays a cached subtree's diagnostics.
        /// </summary>
        public ComposedTemplate ComposeFragment(CompositionRequest request, TemplateReference source)
        {
            if (_compositionCache.TryFindFragment(source, out ComposedTemplate? composedTemplate) && request.ReferenceValidator.CanReuseFragment(composedTemplate))
                request.Diagnostics.AddRange(composedTemplate.Diagnostics);
            else
            {
                // Cache only this fragment's subtree; caller dependencies can include ancestors and siblings.
                composedTemplate = ComposeSource(request, source);

                if (composedTemplate.IsValid && composedTemplate.DeclaredDoctype is null)
                    _compositionCache.StoreFragment(source, composedTemplate);
            }

            return composedTemplate;
        }

        /// <summary>
        /// Composes the requested entry while caching referenced sources and completed fragments.
        /// </summary>
        /// <remarks>Factory-opened readers are closed and caller-supplied readers remain open, including on failure.</remarks>
        public ComposedTemplate Compose(CompositionRequest request)
        {
            int diagnosticCheckpoint = request.Diagnostics.Count;
            if (!request.TryResolveSource(out TemplateReference source))
                return new ComposedTemplate
                (
                    null,
                    [],
                    request.Diagnostics.ToReadOnlyList(diagnosticCheckpoint),
                    []
                );

            return ComposeSource(request, source);
        }
    }
}
