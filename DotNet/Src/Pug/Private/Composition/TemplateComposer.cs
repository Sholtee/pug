/********************************************************************************
* TemplateComposer.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Pug.Composition
{
    using Lexer;
    using Properties;

    /// <summary>
    /// Collects the result of resolving one source's layout and expanding its includes.
    /// </summary>
    internal sealed class TemplateComposer
    {
        #region Private
        private readonly CompositionContext _context;

        private readonly CompositionRequest _request;

        private readonly HashSet<TemplateReference> _dependencies = [];

        private readonly HashSet<UsingToken> _imports = new(TokenizedTemplate.EmptyImports.KeyComparer);

        private readonly int _diagnosticCheckpoint;

        private DoctypeToken? _declaredDoctype;

        // Private so each composition starts with fresh mutable state and the instance cannot escape.
        private TemplateComposer(CompositionContext context, CompositionRequest request)
        {
            _context = context;
            _request = request;
            _diagnosticCheckpoint = request.Diagnostics.Count;
        }

        /// <summary>
        /// Captures this subtree's imports, diagnostics and dependencies, including on failure.
        /// </summary>
        private ComposedTemplate CreateResult(TokenizedTemplate? template = null) => new
        (
            template?.GetBody(_request.CancellationToken),
            _imports,
            _request.Diagnostics.ToReadOnlyList(_diagnosticCheckpoint),
            _dependencies,
            _declaredDoctype
        );

        /// <summary>
        /// Eagerly tokenizes a source at zero indentation and extracts its preamble.
        /// </summary>
        private bool TryTokenizeSource(CompositionRequest request, [NotNullWhen(true)] out TokenizedTemplate? template)
        {
            template = null;

            if (request.Directive is not null && _context.Cache.TryFindSource(request.Source, out TokenizedTemplate? cached))
            {
                request.Diagnostics.AddRange(cached.Diagnostics);
                template = cached;
                return true;
            }

            if (!request.TryOpenSource(_context.SourceFactory, out SourceReader? reader))
                return false;

            using (reader)
            {
                TokenizedTemplate result = new(reader, request.Diagnostics, _context.Lexer, request.CancellationToken);

                // Lexer damage is structurally bounded. Invalid inheritance declarations are not:
                // never choose a parent or reinterpret the fragment after a composition error.
                if (!result.IsValid && result.Diagnostics.Any(static diagnostic => diagnostic is { Origin: DiagnosticOrigin.Composition, Severity: DiagnosticSeverity.Error }))
                    return false;

                if (request.Directive is not null && result.IsValid)
                    _context.Cache.StoreSource(request.Source, result);

                template = result;
                return true;
            }
        }

        /// <summary>
        /// Composes an include fragment or replays a cached subtree's diagnostics.
        /// </summary>
        private ComposedTemplate ComposeFragment(CompositionRequest request)
        {
            if (_context.Cache.TryFindFragment(request.Source, out ComposedTemplate? composedTemplate) && request.ReferenceValidator.CanReuseFragment(composedTemplate))
                request.Diagnostics.AddRange(composedTemplate.Diagnostics);
            else
            {
                // Cache only this fragment's subtree; caller dependencies can include ancestors and siblings.
                composedTemplate = Compose(_context, request);

                if (composedTemplate.IsValid && composedTemplate.DeclaredDoctype is null)
                    _context.Cache.StoreFragment(request.Source, composedTemplate);
            }

            return composedTemplate;
        }

        /// <summary>
        /// Replaces a raw or filtered include with captured literal text.
        /// </summary>
        private TokenizedTemplate ComposeLiteralInclude(CompositionRequest includeRequest, IncludeSlot include)
        {
            // Literal dependencies do not enter the active template reference chain.
            _dependencies.Add(includeRequest.Source);

            if (!includeRequest.TryOpenSource(_context.SourceFactory, out SourceReader? reader))
                return include.Error(_request.CancellationToken);

            using (reader)
            {
                SourceLocation start = reader.Location;

                return include.ReplaceLiteral
                (
                    reader.ReadToEnd(),  // updates the reader.Location
                    new SourceSpan(reader.Document, start, reader.Location),
                    _request.CancellationToken
                );
            }
        }

        /// <summary>
        /// Replaces an ordinary Pug include with a composed or reusable cached fragment.
        /// </summary>
        private TokenizedTemplate ComposeTemplateInclude(CompositionRequest includeRequest, IncludeSlot include)
        {
            ComposedTemplate composedTemplate = ComposeFragment(includeRequest);

            // Failed traversals retain encountered dependencies, including missing sources, so
            // source generation can invalidate cached failures when those inputs change.
            _dependencies.UnionWith(composedTemplate.Dependencies);

            // Report an included doctype (PUG022) even when inheritance failed and no tokens are available.
            if (composedTemplate.DeclaredDoctype is { } doctype)
            {
                _request.Diagnostics.AddCompositionError
                (
                    DiagnosticCode.UnexpectedIncludedDoctype,
                    Resources.TemplateTokenReader_UnexpectedIncludedDoctype,
                    doctype.SourceSpan.Start,
                    doctype.SourceSpan.Document
                );
                return include.Error(_request.CancellationToken);
            }

            // Fragment composition already recorded the failure in the shared diagnostic bag.
            // The caller only needs an error token for parser recovery.
            if (composedTemplate.Tokens is null)
                return include.Error(_request.CancellationToken);

            _imports.UnionWith(composedTemplate.Usings);
            return include.Replace(composedTemplate.Tokens, _request.CancellationToken);
        }

        /// <summary>
        /// Expands includes or marks their diagnosed failures, retaining independent content.
        /// </summary>
        private TokenizedTemplate ComposeIncludes(TokenizedTemplate template)
        {
            while (template.Includes.Count > 0)
            {
                _request.CancellationToken.ThrowIfCancellationRequested();

                IncludeSlot include = template.Includes[0];

                // After expansion, the caller's indent could attach to an unrelated element.
                int next = include.Index + 1;
                while (template.Tokens[next] is NewlineToken)
                    next++;

                if (template.Tokens[next] is IndentToken indent)
                {
                    _request.Diagnostics.AddCompositionError
                    (
                        DiagnosticCode.UnexpectedToken,
                        string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IndentToken)),
                        indent.SourceSpan.Start,
                        indent.SourceSpan.Document
                    );
                    template = include.Error(_request.CancellationToken);
                    continue;
                }

                if (!_request.TryForDirective(include.Declaration, out CompositionRequest? includeRequest))
                {
                    // TryForDirective already reported the path error at this directive.
                    template = include.Error(_request.CancellationToken);
                    continue;
                }

                template = includeRequest.Source.IsLiteral
                    ? ComposeLiteralInclude(includeRequest, include)
                    : ComposeTemplateInclude(includeRequest, include);
            }

            return template;
        }

        /// <summary>
        /// Marks standalone blocks as damaged before expanding surviving includes.
        /// </summary>
        private TokenizedTemplate RejectStandaloneBlocks(TokenizedTemplate template)
        {
            while (template.Blocks.Count > 0)
            {
                _request.CancellationToken.ThrowIfCancellationRequested();

                BlockSlot block = template.Blocks[0];
                _request.Diagnostics.AddCompositionError
                (
                    DiagnosticCode.UnexpectedBlock,
                    Resources.TemplateTokenReader_UnexpectedBlock,
                    block.Declaration.SourceSpan.Start,
                    block.Declaration.SourceSpan.Document
                );

                template = block.Error(_request.CancellationToken);
            }

            return template;
        }

        /// <summary>
        /// Loads the entry or a parent and retains its metadata even if a later layer fails.
        /// </summary>
        private bool TryLoadLayer(CompositionRequest request, [NotNullWhen(true)] out TokenizedTemplate? layer)
        {
            layer = null;

            if (request.Source.Identity.FilePath is not null)
            {
                // Failed references are still dependencies for source generation.
                _dependencies.Add(request.Source);

                if (!request.ReferenceValidator.TryAddReference(request.Source, request.Directive?.Token))
                    return false;
            }

            if (!TryTokenizeSource(request, out layer))
                return false;

            _imports.UnionWith(layer.Usings);
            _declaredDoctype = layer.DeclaredDoctype;
            return true;
        }

        /// <summary>
        /// Resolves inheritance or diagnoses standalone blocks before any includes are expanded.
        /// </summary>
        private bool TryResolveLayout([NotNullWhen(true)] out TokenizedTemplate? layout)
        {
            layout = null;

            if (!TryLoadLayer(_request, out TokenizedTemplate? template))
                return false;

            if (template.Extends is null)
            {
                layout = RejectStandaloneBlocks(template);
                return true;
            }

            InheritanceComposer inheritance = new(_request.Diagnostics, _context.MaxInheritanceExpansionTokens);
            while (template.Extends is { } extends)
            {
                _request.CancellationToken.ThrowIfCancellationRequested();

                inheritance.AddLayer(template);

                if (!_request.TryForDirective(extends, out CompositionRequest? parentRequest) || !TryLoadLayer(parentRequest, out template))
                    return false;
            }

            return inheritance.TryCompose(template, out layout, _request.CancellationToken);
        }
        #endregion

        /// <summary>
        /// Composes this source while retaining active ancestors through include expansion.
        /// </summary>
        public ComposedTemplate Compose()
        {
            // Resolving the first layout layer can open a source before the lexer checks cancellation.
            _request.CancellationToken.ThrowIfCancellationRequested();

            using IDisposable referenceScope = _request.ReferenceValidator.BeginScope();

            return !TryResolveLayout(out TokenizedTemplate? template)
                ? CreateResult()
                : CreateResult
                (
                    ComposeIncludes(template)
                );
        }

        /// <summary>
        /// Composes one source's subtree using fresh, single-use composition state.
        /// </summary>
        /// <remarks>Factory-opened readers are closed and caller-supplied readers remain open, including on failure.</remarks>
        public static ComposedTemplate Compose(CompositionContext context, CompositionRequest request) =>
            new TemplateComposer(context, request).Compose();
    }
}
