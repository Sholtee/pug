/********************************************************************************
* TemplateComposer.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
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
        CSharpParseOptions? parseOptions,
        DiagnosticBag diagnostics,
        CancellationToken cancellationToken
    )
    {
        #region Private
        private readonly ReferenceValidator _referenceValidator = new(diagnostics);

        /// <summary>
        /// Appends unique namespace imports while preserving their source order.
        /// </summary>
        private static void AppendUsings(IEnumerable<NameSyntax> source, ISet<NameSyntax> output)
        {
            foreach (NameSyntax @using in source)
                output.Add(@using);
        }

        /// <summary>
        /// Copies diagnostics from reusable source snapshots and completed fragments into this traversal.
        /// </summary>
        private void AppendDiagnostics(IReadOnlyCollection<SourceDiagnostic> source)
        {
            foreach (SourceDiagnostic diagnostic in source)
                diagnostics.Add(diagnostic);
        }

        /// <summary>
        /// Captures only the diagnostics belonging to this result.
        /// </summary>
        private CompositionResult CreateResult(ComposedTemplate? template, IReadOnlyCollection<TemplateReference> dependencies, int diagnosticCheckpoint = 0) =>
            new(template, diagnostics.ToReadOnlyList(diagnosticCheckpoint), dependencies);

        /// <summary>
        /// Reports source-access failures at the requesting directive, or at the start of an entry document.
        /// </summary>
        private void ReportSourceResolutionFailure(string filePath, SourceDocument? document, ValueToken<string>? reference)
        {
            diagnostics.AddCompositionError
            (
                string.Format
                (
                    Resources.Culture,
                    reference switch
                    {
                        null => Resources.TemplateComposer_SourceResolutionFailed,
                        ExtendsToken => Resources.TemplateTokenReader_ExtendsSourceResolutionFailed,
                        _ => Resources.TemplateTokenReader_IncludeSourceResolutionFailed
                    },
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
                if (!Path.IsPathRooted(filePath) && reference is not null)
                {
                    if (reference.SourceSpan.Document?.FilePath is not { } referringPath)
                    {
                        ReportSourceResolutionFailure(filePath, null, reference);
                        return false;
                    }

                    filePath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(referringPath)), filePath);
                }

                SourceDocument document = new(Path.GetFileName(filePath), Path.GetFullPath(filePath));
                source = new TemplateReference(document, reference is IncludePathToken);
                return true;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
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
        /// <param name="source">The resolved source identity and diagnostic document.</param>
        /// <param name="entryReader">An optional caller-owned entry reader, which is left open even on failure.</param>
        /// <param name="reference">The referring directive, or <see langword="null" /> for an entry template.</param>
        /// <param name="template">The valid tokenized template on success; otherwise, <see langword="null"/>.</param>
        private bool TryTokenizeSource(TemplateReference source, TextReader? entryReader, KeywordValueToken? reference, [NotNullWhen(true)] out TokenizedTemplate? template)
        {
            template = null;

            if (reference is not null && compositionCache.TryFindSource(source, out TokenizedTemplate? cached))
            {
                AppendDiagnostics(cached.Diagnostics);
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
                TokenizedTemplate result = TokenizedTemplate.Create(reader, diagnostics, parseOptions, cancellationToken);

                if (!result.IsValid)
                    return false;

                if (reference is not null)
                    compositionCache.StoreSource(source, result);

                template = result;
                return true;
            }
        }

        /// <summary>
        /// Expands includes in an effective template body, retaining the enclosing stream's terminal token.
        /// </summary>
        /// <param name="template">The template snapshot after inheritance has been applied, if any.</param>
        /// <param name="usings">Normalized imports accumulated so far; newly discovered imports are appended once.</param>
        /// <param name="dependencies">Sources encountered by this fragment, including cached transitive dependencies.</param>
        /// <remarks>
        /// Include slots retain the insertion indentation independently of inserted output.
        /// </remarks>
        /// <param name="tokens">The complete token stream on success; otherwise, <see langword="null"/>.</param>
        private bool TryComposeIncludes(TokenizedTemplate template, ISet<NameSyntax> usings, ISet<TemplateReference> dependencies, [NotNullWhen(true)] out IReadOnlyList<Token>? tokens)
        {
            tokens = null;

            while (template.Includes.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();

                TokenizedTemplate.IncludeSlot include = template.Includes[0];

                IReadOnlyList<Token>? content = null;

                switch (include.Declaration)
                {
                    case IncludePathToken ip:
                    {
                        if (!TryResolveSource(ip.Value, ip, out TemplateReference source))
                            return false;

                        // Record literal dependencies before opening, without adding them to the active reference chain.
                        dependencies.Add(source);

                        if (!TryOpenSource(source, ip, out SourceReader? reader))
                            return false;

                        using (reader)
                        {
                            SourceLocation start = reader.Location;
                            string text = reader.ReadToEnd();

                            content =
                            [
                                new StartPipelessTextToken
                                {
                                    SourceSpan = ip.SourceSpan
                                },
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
                                    MustEscape = true
                                },
                                new EosToken
                                {
                                    SourceSpan = new SourceSpan(reader.Document, reader.Location, reader.Location)
                                }
                            ];
                        }
                        break;
                    }
                    case IncludeToken i:
                    {
                        if (!TryResolveSource(i.Value, i, out TemplateReference source))
                            return false;

                        ComposedTemplate composedTemplate;

                        if (compositionCache.TryFindFragment(source, out CompositionResult fragment) && _referenceValidator.CanReuseFragment(fragment))
                        {
                            dependencies.UnionWith(fragment.Dependencies);
                            AppendDiagnostics(fragment.Diagnostics);
                            composedTemplate = fragment.Template!.Value;
                        }
                        else
                        {
                            // Cache only this fragment's subtree; caller dependencies can include ancestors and siblings.
                            HashSet<TemplateReference> fragmentDependencies = [];

                            int diagnosticCheckpoint = diagnostics.Count;
                            bool success = TryComposeSource(source, null, i, fragmentDependencies, out composedTemplate);

                            // Failed traversals must retain encountered dependencies, including missing sources.
                            dependencies.UnionWith(fragmentDependencies);

                            if (!success)
                                return false;

                            compositionCache.StoreFragment
                            (
                                source,
                                CreateResult(composedTemplate, fragmentDependencies, diagnosticCheckpoint)
                            );
                        }

                        AppendUsings(composedTemplate.Usings, usings);
                        content = composedTemplate.Tokens;
                        break;
                    }
                    default:
                    {
                        Debug.Fail($"Unknown include {include.GetType().Name}");
                        break;
                    }
                }

                template = include.Replace(content!, cancellationToken);
            }

            tokens = template.Body;
            return true;
        }

        /// <summary>
        /// Applies inheritance at zero indentation before expanding surviving includes.
        /// </summary>
        private bool TryComposeInheritance(TokenizedTemplate template, ISet<NameSyntax> usings, ISet<TemplateReference> dependencies, [NotNullWhen(true)] out TokenizedTemplate? result)
        {
            result = null;

            int errorCheckpoint = diagnostics.ErrorCount;
            InheritanceComposer composer = new(diagnostics);

            while (template.Extends is { } extends)
            {
                cancellationToken.ThrowIfCancellationRequested();

                composer.AddLayer(template, cancellationToken);

                if (!TryResolveSource(extends.Value, extends, out TemplateReference parent) || !_referenceValidator.TryAddReference(parent, extends, dependencies))
                    return false;

                if (!TryTokenizeSource(parent, null, extends, out TokenizedTemplate? parentTemplate))
                    return false;

                template = parentTemplate;

                AppendUsings(template.Usings, usings);
            }

            TokenizedTemplate inherited = composer.Compose(template, cancellationToken);

            if (diagnostics.ErrorCount != errorCheckpoint)
                return false;

            result = inherited;
            return true;
        }

        /// <summary>
        /// Composes a source at zero indentation, retaining its active references through include expansion.
        /// </summary>
        private bool TryComposeSource
        (
            TemplateReference source,
            TextReader? entryReader,
            KeywordValueToken? reference,
            ISet<TemplateReference> dependencies,
            out ComposedTemplate result
        )
        {
            result = default;

            HashSet<NameSyntax> usings = HashSet<NameSyntax>.Create
            (
                static @using => @using.ToFullString(),
                StringComparer.Ordinal
            );

            using ReferenceValidator.Scope referenceScope = _referenceValidator.BeginScope();

            if (!_referenceValidator.TryAddReference(source, reference, dependencies) || !TryTokenizeSource(source, entryReader, reference, out TokenizedTemplate? template))
                return false;

            AppendUsings(template.Usings, usings);

            // Resolve inheritance before expanding includes, retaining ancestors in the active chain.
            if (template.Extends is not null)
            {
                if (!TryComposeInheritance(template, usings, dependencies, out TokenizedTemplate? inherited))
                    return false;

                template = inherited;
            }
            else if (template.Blocks.Count > 0)
            {
                BlockToken block = template.Blocks[0].Declaration;
                diagnostics.AddCompositionError(Resources.TemplateTokenReader_UnexpectedBlock, block.SourceSpan.Start, block.SourceSpan.Document);
                return false;
            }

            if (!TryComposeIncludes(template, usings, dependencies, out IReadOnlyList<Token>? tokens))
                return false;

            result = new ComposedTemplate(tokens, usings);
            return true;
        }

        private CompositionResult Compose(TemplateReference source, TextReader? entryReader)
        {
            HashSet<TemplateReference> dependencies = [];

            return CreateResult
            (
                TryComposeSource(source, entryReader, null, dependencies, out ComposedTemplate template) ? template : null,
                dependencies
            );
        }
        #endregion

        /// <summary>
        /// Composes a physical entry template and closes all sources opened by the factory before returning.
        /// </summary>
        public static CompositionResult Compose(string filePath, Func<SourceDocument, TextReader> sourceFactory, CSharpParseOptions? parseOptions = null, CancellationToken cancellationToken = default)
        {
            TemplateComposer composer = new(sourceFactory, new TemplateCompositionCache(), parseOptions, new DiagnosticBag(), cancellationToken);

            return composer.TryResolveSource(filePath, null, out TemplateReference source)
                ? composer.Compose(source, null)
                : composer.CreateResult(null, []);
        }

        /// <summary>
        /// Composes a registered source, retaining dependencies on both success and failure.
        /// </summary>
        public static CompositionResult Compose
        (
            SourceDocument document,
            Func<SourceDocument, TextReader> sourceFactory,
            TemplateCompositionCache compositionCache,
            CSharpParseOptions? parseOptions = null,
            CancellationToken cancellationToken = default
        )
        {
            TemplateComposer composer = new(sourceFactory, compositionCache, parseOptions, new DiagnosticBag(), cancellationToken);

            return composer.Compose(new TemplateReference(document), null);
        }

        /// <summary>
        /// Composes caller-owned template text and closes all included and extended sources before returning.
        /// </summary>
        public static CompositionResult Compose
        (
            SourceDocument? document,
            TextReader sourceReader,
            Func<SourceDocument, TextReader> sourceFactory,
            CSharpParseOptions? parseOptions = null,
            CancellationToken cancellationToken = default
        ) =>
            Compose(document, sourceReader, sourceFactory, new TemplateCompositionCache(), parseOptions, cancellationToken);

        /// <summary>
        /// Composes caller-owned template text while caching its referenced sources and completed fragments.
        /// </summary>
        public static CompositionResult Compose
        (
            SourceDocument? document,
            TextReader sourceReader,
            Func<SourceDocument, TextReader> sourceFactory,
            TemplateCompositionCache compositionCache,
            CSharpParseOptions? parseOptions = null,
            CancellationToken cancellationToken = default
        )
        {
            TemplateComposer composer = new(sourceFactory, compositionCache, parseOptions, new DiagnosticBag(), cancellationToken);

            return composer.Compose(new TemplateReference(document), sourceReader);
        }
    }
}
