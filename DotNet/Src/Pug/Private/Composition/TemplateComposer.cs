/********************************************************************************
* TemplateComposer.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Lexer;
    using Properties;

    /// <summary>
    /// Owns the evolving snapshot and result state for one source's composed subtree.
    /// </summary>
    internal sealed class TemplateComposer
    {
        #region Private
        private readonly TemplateCompositionContext _context;

        private readonly CompositionRequest _request;

        private readonly HashSet<TemplateReference> _dependencies = [];

        private readonly HashSet<NameSyntax> _imports = new(TokenizedTemplate.EmptyImports.KeyComparer);

        private readonly int _diagnosticCheckpoint;

        private TokenizedTemplate _template = null!;

        // Private so each composition starts with fresh mutable state and the instance cannot escape.
        private TemplateComposer(TemplateCompositionContext context, CompositionRequest request)
        {
            _context = context;
            _request = request;
            _diagnosticCheckpoint = request.Diagnostics.Count;
        }

        /// <summary>
        /// Captures this subtree's imports, diagnostics and dependencies, including on failure.
        /// </summary>
        private ComposedTemplate CreateResult(IReadOnlyList<Token>? tokens = null) => new
        (
            tokens,
            _imports,
            _request.Diagnostics.ToReadOnlyList(_diagnosticCheckpoint),
            _dependencies,
            _template?.DeclaredDoctype
        );

        /// <summary>
        /// Merges imports from the entry, its parents and accepted fragments.
        /// </summary>
        private void AddImports(IReadOnlyCollection<NameSyntax> imports)
        {
            if (imports.Count > 0)
                _imports.UnionWith(imports);
        }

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
                TokenizedTemplate result = TokenizedTemplate.Create(reader, request.Diagnostics, _context.Lexer, request.CancellationToken);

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

            IReadOnlyList<Token> content;
            using (reader)
            {
                SourceLocation start = reader.Location;
                // Read before constructing SourceSpan: ReadToEnd advances reader.Location.
                string text = reader.ReadToEnd();
                bool filtered = include.Declaration is IncludePathToken;

                // Filter bodies consume pipeless text; ordinary raw includes are trusted output statements.
                content =
                [
                    filtered
                        ? new StartPipelessTextToken { SourceSpan = include.Declaration.Token.SourceSpan }
                        : new PipeToken { SourceSpan = include.Declaration.Token.SourceSpan },
                    new TextInterpolationToken
                    {
                        SourceSpan = new SourceSpan(reader.Document, start, reader.Location),
                        Expression = new CSharpSyntax<ExpressionSyntax>
                        (
                            SyntaxFactory.LiteralExpression
                            (
                                SyntaxKind.StringLiteralExpression,
                                SyntaxFactory.Literal(text)
                            ),
                            null
                        ),
                        MustEscape = filtered
                    },
                    new EosToken
                    {
                        SourceSpan = new SourceSpan(reader.Document, reader.Location, reader.Location)
                    }
                ];
            }

            return include.Replace(content, _request.CancellationToken);
        }

        /// <summary>
        /// Replaces an ordinary PUG include with a composed or reusable cached fragment.
        /// </summary>
        private TokenizedTemplate ComposeTemplateInclude(CompositionRequest includeRequest, IncludeSlot include)
        {
            ComposedTemplate composedTemplate = ComposeFragment(includeRequest);

            // Failed traversals retain encountered dependencies, including missing sources, so
            // source generation can invalidate cached failures when those inputs change.
            _dependencies.UnionWith(composedTemplate.Dependencies);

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

            if (composedTemplate.Tokens is null)
                return include.Error(_request.CancellationToken);

            AddImports(composedTemplate.Usings);
            return include.Replace(composedTemplate.Tokens, _request.CancellationToken);
        }

        /// <summary>
        /// Expands includes or marks their diagnosed failures, retaining independent content.
        /// </summary>
        private void ComposeIncludes()
        {
            while (_template.Includes.Count > 0)
            {
                _request.CancellationToken.ThrowIfCancellationRequested();

                IncludeSlot include = _template.Includes[0];

                if (!_request.TryForDirective(include.Declaration, out CompositionRequest? includeRequest))
                {
                    _template = include.Error(_request.CancellationToken);
                    continue;
                }

                _template = includeRequest.Source.IsLiteral
                    ? ComposeLiteralInclude(includeRequest, include)
                    : ComposeTemplateInclude(includeRequest, include);
            }
        }

        /// <summary>
        /// Marks standalone blocks as damaged before expanding surviving includes.
        /// </summary>
        private void RejectStandaloneBlocks()
        {
            while (_template.Blocks.Count > 0)
            {
                _request.CancellationToken.ThrowIfCancellationRequested();

                BlockSlot block = _template.Blocks[0];
                _request.Diagnostics.AddCompositionError
                (
                    DiagnosticCode.UnexpectedBlock,
                    Resources.TemplateTokenReader_UnexpectedBlock,
                    block.Declaration.SourceSpan.Start,
                    block.Declaration.SourceSpan.Document
                );

                _template = block.Error(_request.CancellationToken);
            }
        }

        /// <summary>
        /// Records physical dependencies before validation so failed references remain in the result.
        /// </summary>
        private bool TryAddReference(CompositionRequest sourceRequest)
        {
            if (sourceRequest.Source.Identity.FilePath is null)
                return true;

            _dependencies.Add(sourceRequest.Source);
            return sourceRequest.ReferenceValidator.TryAddReference(sourceRequest.Source, sourceRequest.Directive?.Token);
        }

        /// <summary>
        /// Applies inheritance at zero indentation before expanding surviving includes.
        /// </summary>
        private bool TryComposeInheritance()
        {
            InheritanceComposer inheritance = new(_request.Diagnostics);

            while (_template.Extends is { } extends)
            {
                _request.CancellationToken.ThrowIfCancellationRequested();

                inheritance.AddLayer(_template);

                if
                (
                    !_request.TryForDirective(extends, out CompositionRequest? parentRequest) ||
                    !TryAddReference(parentRequest) ||
                    !TryTokenizeSource(parentRequest, out TokenizedTemplate? parentTemplate)
                )
                    return false;

                // Every resolved layer contributes imports, even if it supplies no operations.
                AddImports(parentTemplate.Usings);

                _template = parentTemplate;
            }

            // Parent lexer diagnostics do not make the layout unavailable. Only failures
            // applying inheritance operations invalidate this composition boundary.
            int errorCheckpoint = _request.Diagnostics.ErrorCount;
            _template = inheritance.Compose(_template, _request.CancellationToken);
            return _request.Diagnostics.ErrorCount == errorCheckpoint;
        }
        #endregion

        /// <summary>
        /// Composes this source while retaining active ancestors through include expansion.
        /// </summary>
        public ComposedTemplate Compose()
        {
            using IDisposable referenceScope = _request.ReferenceValidator.BeginScope();

            if (!TryAddReference(_request) || !TryTokenizeSource(_request, out TokenizedTemplate? template))
                return CreateResult();

            _template = template;
            AddImports(template.Usings);

            // Resolve inheritance before expanding includes, retaining ancestors in the active chain.
            if (_template.Extends is not null)
            {
                if (!TryComposeInheritance())
                    return CreateResult();
            }
            else
                RejectStandaloneBlocks();

            ComposeIncludes();

            return CreateResult
            (
                _template.GetBody(_request.CancellationToken)
            );
        }

        /// <summary>
        /// Composes one source's subtree using fresh, single-use composition state.
        /// </summary>
        /// <remarks>Factory-opened readers are closed and caller-supplied readers remain open, including on failure.</remarks>
        public static ComposedTemplate Compose(TemplateCompositionContext context, CompositionRequest request) =>
            new TemplateComposer(context, request).Compose();
    }
}
