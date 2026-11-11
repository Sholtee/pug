/********************************************************************************
* TemplateComposer.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Lexer;
    using Properties;

    /// <summary>
    /// Coordinates source loading, inheritance, and includes into a complete token sequence and namespace list.
    /// </summary>
    /// <remarks>
    /// Referenced tokens and completed fragments share the source snapshot's lifetime.
    /// All referenced sources, including literal includes, must remain stable for that lifetime.
    /// </remarks>
    internal sealed class TemplateComposer
    (
        Func<SourceDocument, TextReader> sourceFactory,
        TemplateCompositionCache compositionCache,
        Lexer lexer,
        DiagnosticBag diagnostics,
        CancellationToken cancellationToken
    )
    {
        #region Private
        private readonly ReferenceValidator _referenceValidator = new(diagnostics);

        /// <summary>
        /// Reports source-access failures at the requesting directive, or at the start of an entry document.
        /// </summary>
        private void ReportSourceResolutionFailure(string filePath, SourceDocument? document, ValueToken<string>? reference)
        {
            (DiagnosticCode code, string messageFormat) = reference switch
            {
                null => (DiagnosticCode.SourceResolutionFailed, Resources.TemplateComposer_SourceResolutionFailed),
                ExtendsToken => (DiagnosticCode.ExtendsSourceResolutionFailed, Resources.TemplateTokenReader_ExtendsSourceResolutionFailed),
                _ => (DiagnosticCode.IncludeSourceResolutionFailed, Resources.TemplateTokenReader_IncludeSourceResolutionFailed)
            };

            diagnostics.AddCompositionError
            (
                code,
                string.Format
                (
                    Resources.Culture,
                    messageFormat,
                    reference?.Value ?? Path.GetFileName(filePath)
                ),
                reference?.SourceSpan.Start ?? new SourceLocation(1, 1),
                reference is null ? document : reference.SourceSpan.Document
            );
        }

        /// <summary>
        /// Resolves a source identity without opening a reader, so cache lookups can precede source I/O.
        /// </summary>
        private bool TryResolveSource(string filePath, ValueToken<string>? reference, out TemplateReference source)
        {
            source = default;

            try
            {
                // Normalize references before source identity and cache lookup; entry paths stay exact.
                if (reference is not null && !Path.HasExtension(filePath))
                    filePath += ".pug";

                if (!Path.IsPathRooted(filePath) && reference is not null)
                {
                    if (reference.SourceSpan.Document?.FilePath is not { } referringPath)
                    {
                        ReportSourceResolutionFailure(filePath, null, reference);
                        return false;
                    }

                    filePath = Path.Combine
                    (
                        Path.GetDirectoryName
                        (
                            Path.GetFullPath(referringPath)
                        ),
                        filePath
                    );
                }

                source = new TemplateReference
                (
                    new SourceDocument
                    (
                        Path.GetFileName(filePath),
                        Path.GetFullPath(filePath)
                    ),
                    reference is IncludePathToken || reference is IncludeToken && Path.GetExtension(filePath) is not ".pug"
                );

                return true;
            }
            catch (Exception)
            {
                ReportSourceResolutionFailure(filePath, null, reference);
                return false;
            }
        }

        /// <summary>
        /// Opens a resolved source and transfers ownership of the returned reader to the caller.
        /// </summary>
        /// <remarks>Disposing the returned reader also closes the factory's reader.</remarks>
        private bool TryOpenSource(TemplateReference source, ValueToken<string>? reference, [NotNullWhen(true)] out SourceReader? reader)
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
                ReportSourceResolutionFailure(source.Identity.FilePath!, source.Document, reference);
                reader = null;
                return false;
            }
        }

        /// <summary>
        /// Eagerly tokenizes a source at zero indentation and extracts its preamble.
        /// </summary>
        private bool TryTokenizeSource(TemplateReference source, TextReader? entryReader, KeywordValueToken? reference, [NotNullWhen(true)] out TokenizedTemplate? template)
        {
            template = null;

            if (reference is not null && compositionCache.TryFindSource(source, out TokenizedTemplate? cached))
            {
                diagnostics.AddRange(cached.Diagnostics);
                template = cached;
                return true;
            }

            SourceReader? reader;
            if (entryReader is null)
            {
                if (!TryOpenSource(source, reference, out reader))
                    return false;
            }
            else
                reader = new SourceReader(entryReader, source.Document, leaveOpen: true);

            using (reader)
            {
                TokenizedTemplate result = TokenizedTemplate.Create(reader, diagnostics, lexer, cancellationToken);

                // Lexer damage is structurally bounded. Invalid inheritance declarations are not:
                // never choose a parent or reinterpret the fragment after a composition error.
                if (!result.IsValid && result.Diagnostics.Any(static diagnostic => diagnostic is { Origin: DiagnosticOrigin.Composition, Severity: DiagnosticSeverity.Error }))
                    return false;

                if (reference is not null && result.IsValid)
                    compositionCache.StoreSource(source, result);

                template = result;
                return true;
            }
        }

        /// <summary>
        /// Replaces a raw or filtered include with captured literal text.
        /// </summary>
        private TokenizedTemplate ComposeLiteralInclude(IncludeSlot include, TemplateReference source, ISet<TemplateReference> dependencies, Token leadingToken, bool mustEscape)
        {
            // Record literal dependencies before opening, without adding them to the active reference chain.
            dependencies.Add(source);

            if (!TryOpenSource(source, include.Declaration.Token, out SourceReader? reader))
                return include.Error(cancellationToken);

            IReadOnlyList<Token> content;
            using (reader)
            {
                SourceLocation start = reader.Location;
                // Read before constructing SourceSpan: ReadToEnd advances reader.Location to the end of the content.
                string text = reader.ReadToEnd();

                // Filter bodies consume pipeless text; ordinary raw includes are trusted output statements.
                content =
                [
                    leadingToken,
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
                        MustEscape = mustEscape
                    },
                    new EosToken
                    {
                        SourceSpan = new SourceSpan(reader.Document, reader.Location, reader.Location)
                    }
                ];
            }

            return include.Replace(content, cancellationToken);
        }

        /// <summary>
        /// Replaces an ordinary PUG include with a composed or reusable cached fragment.
        /// </summary>
        private TokenizedTemplate ComposeTemplateInclude(IncludeSlot include, TemplateReference source, ISet<TemplateReference> dependencies, IncludeToken declaration)
        {
            if (compositionCache.TryFindFragment(source, out ComposedTemplate? composedTemplate) && _referenceValidator.CanReuseFragment(composedTemplate))
                diagnostics.AddRange(composedTemplate.Diagnostics);
            else
            {
                // Cache only this fragment's subtree; caller dependencies can include ancestors and siblings.
                composedTemplate = ComposeSource(source, null, declaration);

                if (composedTemplate.IsValid && composedTemplate.DeclaredDoctype is null)
                    compositionCache.StoreFragment(source, composedTemplate);
            }

            // Failed traversals must retain encountered dependencies, including missing sources.
            // Source generation fingerprints these inputs in TemplateGeneration.Create so changes
            // to broken or missing dependencies invalidate previously cached generation failures.
            dependencies.UnionWith(composedTemplate.Dependencies);

            if (composedTemplate.DeclaredDoctype is { } doctype)
            {
                diagnostics.AddCompositionError
                (
                    DiagnosticCode.UnexpectedIncludedDoctype,
                    Resources.TemplateTokenReader_UnexpectedIncludedDoctype,
                    doctype.SourceSpan.Start,
                    doctype.SourceSpan.Document
                );
                return include.Error(cancellationToken);
            }

            if (composedTemplate.Tokens is null)
                return include.Error(cancellationToken);

            return include.Replace(composedTemplate, cancellationToken);
        }

        /// <summary>
        /// Expands includes or marks their diagnosed failures, retaining independent content and the terminal token.
        /// </summary>
        private void ComposeIncludes(ref TokenizedTemplate template, ISet<TemplateReference> dependencies)
        {
            while (template.Includes.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();

                IncludeSlot include = template.Includes[0];
                ValueToken<string> declaration = include.Declaration.Token;

                if (!TryResolveSource(declaration.Value, declaration, out TemplateReference source))
                {
                    template = include.Error(cancellationToken);
                    continue;
                }

                template = include.Declaration switch
                {
                    IncludePathToken => ComposeLiteralInclude
                    (
                        include,
                        source,
                        dependencies,
                        new StartPipelessTextToken
                        {
                            SourceSpan = declaration.SourceSpan
                        },
                        mustEscape: true
                    ),
                    IncludeToken when source.IsLiteral => ComposeLiteralInclude
                    (
                        include,
                        source,
                        dependencies,
                        new PipeToken
                        {
                            SourceSpan = declaration.SourceSpan
                        },
                        mustEscape: false
                    ),
                    IncludeToken includeToken => ComposeTemplateInclude(include, source, dependencies, includeToken)
                };
            }
        }

        /// <summary>
        /// Applies inheritance at zero indentation before expanding surviving includes.
        /// </summary>
        private bool TryComposeInheritance(ref TokenizedTemplate template, ISet<TemplateReference> dependencies)
        {
            InheritanceComposer composer = new(diagnostics);

            while (template.Extends is { } extends)
            {
                cancellationToken.ThrowIfCancellationRequested();

                composer.AddLayer(template);

                if (!TryResolveSource(extends.Value, extends, out TemplateReference parent) || !_referenceValidator.TryAddReference(parent, extends, dependencies))
                    return false;

                if (!TryTokenizeSource(parent, null, extends, out TokenizedTemplate? parentTemplate))
                    return false;

                // Merge the parent's imports while resolving the inheritance chain.
                template = template.Inherit(parentTemplate, cancellationToken);
            }

            // Parent lexer diagnostics do not make the layout unavailable. Only failures
            // applying inheritance operations invalidate this composition boundary.
            int errorCheckpoint = diagnostics.ErrorCount;
            template = composer.Compose(template, cancellationToken);
            return diagnostics.ErrorCount == errorCheckpoint;
        }

        /// <summary>
        /// Composes a source at zero indentation, retaining its active references through include expansion.
        /// </summary>
        private ComposedTemplate ComposeSource(TemplateReference source, TextReader? entryReader, KeywordValueToken? reference)
        {
            int diagnosticCheckpoint = diagnostics.Count;
            HashSet<TemplateReference> dependencies = [];
            TokenizedTemplate? template = null;

            using ReferenceValidator.Scope referenceScope = _referenceValidator.BeginScope();

            if (!_referenceValidator.TryAddReference(source, reference, dependencies) || !TryTokenizeSource(source, entryReader, reference, out template))
                return CreateResult();

            // Resolve inheritance before expanding includes, retaining ancestors in the active chain.
            if (template.Extends is not null)
            {
                if (!TryComposeInheritance(ref template, dependencies))
                    return CreateResult();
            }
            else
                while (template.Blocks.Count > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    BlockSlot block = template.Blocks[0];
                    diagnostics.AddCompositionError
                    (
                        DiagnosticCode.UnexpectedBlock,
                        Resources.TemplateTokenReader_UnexpectedBlock,
                        block.Declaration.SourceSpan.Start,
                        block.Declaration.SourceSpan.Document
                    );

                    template = block.Error(cancellationToken);
                }

            ComposeIncludes(ref template, dependencies);

            return CreateResult
            (
                template.GetBody(cancellationToken)
            );

            ComposedTemplate CreateResult(IReadOnlyList<Token>? tokens = null) => new
            (
                tokens,
                template?.Usings ?? [],
                diagnostics.ToReadOnlyList(diagnosticCheckpoint),
                dependencies,
                template?.DeclaredDoctype
            );
        }
        #endregion

        /// <summary>
        /// Composes a physical entry template and closes all sources opened by the factory before returning.
        /// </summary>
        public static ComposedTemplate Compose
        (
            string filePath,
            Func<SourceDocument, TextReader> sourceFactory,
            DiagnosticBag diagnostics,
            Lexer lexer,
            CancellationToken cancellationToken = default
        )
        {
            int diagnosticCheckpoint = diagnostics.Count;

            TemplateComposer composer = new
            (
                sourceFactory,
                new TemplateCompositionCache(),
                lexer,
                diagnostics,
                cancellationToken
            );

            return composer.TryResolveSource(filePath, null, out TemplateReference source)
                ? composer.ComposeSource(source, null, null)
                : new ComposedTemplate
                (
                    null,
                    [],
                    diagnostics.ToReadOnlyList(diagnosticCheckpoint),
                    []
                );
        }

        /// <summary>
        /// Composes a registered source, retaining dependencies on both success and failure.
        /// </summary>
        public static ComposedTemplate Compose
        (
            SourceDocument document,
            Func<SourceDocument, TextReader> sourceFactory,
            TemplateCompositionCache compositionCache,
            DiagnosticBag diagnostics,
            Lexer lexer,
            CancellationToken cancellationToken = default
        )
        {
            TemplateComposer composer = new(sourceFactory, compositionCache, lexer, diagnostics, cancellationToken);

            return composer.ComposeSource
            (
                new TemplateReference(document),
                null,
                null
            );
        }

        /// <summary>
        /// Composes caller-owned template text and closes all included and extended sources before returning.
        /// </summary>
        public static ComposedTemplate Compose
        (
            SourceDocument? document,
            TextReader sourceReader,
            Func<SourceDocument, TextReader> sourceFactory,
            DiagnosticBag diagnostics,
            Lexer lexer,
            CancellationToken cancellationToken = default
        ) => Compose
        (
            document,
            sourceReader,
            sourceFactory,
            new TemplateCompositionCache(),
            diagnostics,
            lexer,
            cancellationToken
        );

        /// <summary>
        /// Composes caller-owned template text while caching its referenced sources and completed fragments.
        /// </summary>
        public static ComposedTemplate Compose
        (
            SourceDocument? document,
            TextReader sourceReader,
            Func<SourceDocument, TextReader> sourceFactory,
            TemplateCompositionCache compositionCache,
            DiagnosticBag diagnostics,
            Lexer lexer,
            CancellationToken cancellationToken = default
        )
        {
            TemplateComposer composer = new(sourceFactory, compositionCache, lexer, diagnostics, cancellationToken);

            return composer.ComposeSource
            (
                new TemplateReference(document),
                sourceReader,
                null
            );
        }
    }
}
