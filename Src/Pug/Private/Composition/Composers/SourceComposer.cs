/********************************************************************************
* SourceComposer.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Lexer;
    using Properties;

    /// <summary>
    /// Owns the evolving snapshot and result state for one source's composed subtree.
    /// </summary>
    internal sealed class SourceComposer(TemplateComposer composer, CompositionRequest request)
    {
        #region Private
        private readonly HashSet<TemplateReference> _dependencies = [];

        private readonly int _diagnosticCheckpoint = request.Diagnostics.Count;

        private TokenizedTemplate _template = null!;

        /// <summary>
        /// Captures only this subtree's diagnostics and dependencies, including on failure.
        /// </summary>
        private ComposedTemplate CreateResult(IReadOnlyList<Token>? tokens = null) => new
        (
            tokens,
            _template?.Usings ?? [],
            request.Diagnostics.ToReadOnlyList(_diagnosticCheckpoint),
            _dependencies,
            _template?.DeclaredDoctype
        );

        /// <summary>
        /// Replaces a raw or filtered include with captured literal text.
        /// </summary>
        private TokenizedTemplate ComposeLiteralInclude(CompositionRequest includeRequest, IncludeSlot include, TemplateReference source)
        {
            // Literal dependencies do not enter the active template reference chain.
            _dependencies.Add(source);

            if (!composer.TryOpenSource(includeRequest, source, out SourceReader? reader))
                return include.Error(request.CancellationToken);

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

            return include.Replace(content, request.CancellationToken);
        }

        /// <summary>
        /// Replaces an ordinary PUG include with a composed or reusable cached fragment.
        /// </summary>
        private TokenizedTemplate ComposeTemplateInclude(CompositionRequest includeRequest, IncludeSlot include, TemplateReference source)
        {
            ComposedTemplate composedTemplate = composer.ComposeFragment(includeRequest, source);

            // Failed traversals retain encountered dependencies, including missing sources, so
            // source generation can invalidate cached failures when those inputs change.
            _dependencies.UnionWith(composedTemplate.Dependencies);

            if (composedTemplate.DeclaredDoctype is { } doctype)
            {
                request.Diagnostics.AddCompositionError
                (
                    DiagnosticCode.UnexpectedIncludedDoctype,
                    Resources.TemplateTokenReader_UnexpectedIncludedDoctype,
                    doctype.SourceSpan.Start,
                    doctype.SourceSpan.Document
                );
                return include.Error(request.CancellationToken);
            }

            if (composedTemplate.Tokens is null)
                return include.Error(request.CancellationToken);

            return include.Replace(composedTemplate, request.CancellationToken);
        }

        /// <summary>
        /// Expands includes or marks their diagnosed failures, retaining independent content.
        /// </summary>
        private void ComposeIncludes()
        {
            while (_template.Includes.Count > 0)
            {
                request.CancellationToken.ThrowIfCancellationRequested();

                IncludeSlot include = _template.Includes[0];
                CompositionRequest includeRequest = request.ForReference(include.Declaration.Token);

                if (!includeRequest.TryResolveSource(out TemplateReference source))
                {
                    _template = include.Error(request.CancellationToken);
                    continue;
                }

                _template = source.IsLiteral
                    ? ComposeLiteralInclude(includeRequest, include, source)
                    : ComposeTemplateInclude(includeRequest, include, source);
            }
        }

        /// <summary>
        /// Marks standalone blocks as damaged before expanding surviving includes.
        /// </summary>
        private void RejectStandaloneBlocks()
        {
            while (_template.Blocks.Count > 0)
            {
                request.CancellationToken.ThrowIfCancellationRequested();

                BlockSlot block = _template.Blocks[0];
                request.Diagnostics.AddCompositionError
                (
                    DiagnosticCode.UnexpectedBlock,
                    Resources.TemplateTokenReader_UnexpectedBlock,
                    block.Declaration.SourceSpan.Start,
                    block.Declaration.SourceSpan.Document
                );

                _template = block.Error(request.CancellationToken);
            }
        }

        /// <summary>
        /// Records physical dependencies before validation so failed references remain in the result.
        /// </summary>
        private bool TryAddReference(TemplateReference source, ValueToken<string>? reference)
        {
            if (source.Identity.FilePath is null)
                return true;

            _dependencies.Add(source);
            return request.ReferenceValidator.TryAddReference(source, reference);
        }

        /// <summary>
        /// Applies inheritance at zero indentation before expanding surviving includes.
        /// </summary>
        private bool TryComposeInheritance()
        {
            InheritanceComposer inheritance = new(request.Diagnostics);

            while (_template.Extends is { } extends)
            {
                request.CancellationToken.ThrowIfCancellationRequested();

                inheritance.AddLayer(_template);
                CompositionRequest parentRequest = request.ForReference(extends);

                if
                (
                    !parentRequest.TryResolveSource(out TemplateReference parent) ||
                    !TryAddReference(parent, extends) ||
                    !composer.TryTokenizeSource(parentRequest, parent, out TokenizedTemplate? parentTemplate)
                )
                    return false;

                // Merge the parent's imports while resolving the inheritance chain.
                _template = _template.Inherit(parentTemplate, request.CancellationToken);
            }

            // Parent lexer diagnostics do not make the layout unavailable. Only failures
            // applying inheritance operations invalidate this composition boundary.
            int errorCheckpoint = request.Diagnostics.ErrorCount;
            _template = inheritance.Compose(_template, request.CancellationToken);
            return request.Diagnostics.ErrorCount == errorCheckpoint;
        }
        #endregion

        /// <summary>
        /// Composes this source while retaining active ancestors through include expansion.
        /// </summary>
        public ComposedTemplate Compose(TemplateReference source)
        {
            using ReferenceValidator.Scope referenceScope = request.ReferenceValidator.BeginScope();

            if
            (
                !TryAddReference(source, request.Reference) ||
                !composer.TryTokenizeSource(request, source, out TokenizedTemplate? template)
            )
                return CreateResult();

            _template = template;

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
                _template.GetBody(request.CancellationToken)
            );
        }
    }
}
