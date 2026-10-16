/********************************************************************************
* TemplateComposer.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Exceptions;
    using Lexer;

    /// <summary>
    /// Coordinates source loading, inheritance, and includes into a complete token sequence and namespace list.
    /// </summary>
    /// <remarks>
    /// Referenced tokens and completed fragments share the source snapshot's lifetime.
    /// All referenced sources, including literal includes, must remain stable for that lifetime.
    /// </remarks>
    internal sealed partial class TemplateComposer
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
        /// Applies inheritance at zero indentation before expanding surviving includes.
        /// </summary>
        private TokenizedTemplate ComposeInheritance(TokenizedTemplate template, ISet<NameSyntax> usings, ISet<TemplateReference> dependencies)
        {
            InheritanceComposer composer = new(diagnostics);

            while (template.Extends is { } extends)
            {
                cancellationToken.ThrowIfCancellationRequested();

                composer.AddLayer(template, cancellationToken);

                TemplateReference parent = ResolveSource(extends.Value, extends);

                if (!_referenceValidator.TryAddReference(parent, extends, dependencies))
                    throw SourceException.FromDiagnostics(diagnostics.ToReadOnlyList());

                template = TokenizeSource(parent, null, extends);

                AppendUsings(template.Usings, usings);
            }

            TokenizedTemplate result = composer.Compose(template, cancellationToken);

            if (diagnostics.HasErrors)
                throw SourceException.FromDiagnostics(diagnostics.ToReadOnlyList());

            return result;
        }

        /// <summary>
        /// Composes one independent zero-offset fragment and publishes it only after success.
        /// </summary>
        private CompositionResult ComposeFragment(TemplateReference source, IncludeToken reference, ISet<TemplateReference> dependencies)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (compositionCache.TryFindFragment(source, out CompositionResult fragment) && _referenceValidator.CanReuseFragment(fragment))
            {
                dependencies.UnionWith(fragment.Dependencies);
                return fragment;
            }

            // Cache only this fragment's subtree; caller dependencies can include ancestors and siblings.
            HashSet<TemplateReference> fragmentDependencies = [];

            try
            {
                CompositionResult result = new
                (
                    ComposeSource(source, null, reference, fragmentDependencies),
                    null,
                    fragmentDependencies
                );

                compositionCache.StoreFragment(source, result);

                return result;
            }
            finally
            {
                // Failed traversals must retain encountered dependencies, including missing sources.
                dependencies.UnionWith(fragmentDependencies);
            }
        }

        /// <summary>
        /// Composes a source at zero indentation, retaining its active references through include expansion.
        /// </summary>
        private ComposedTemplate ComposeSource(TemplateReference source, TextReader? entryReader, KeywordValueToken? reference, ISet<TemplateReference> dependencies)
        {
            cancellationToken.ThrowIfCancellationRequested();

            HashSet<NameSyntax> usings = HashSet<NameSyntax>.Create
            (
                static @using => @using.ToFullString(),
                StringComparer.Ordinal
            );

            using ReferenceValidator.Scope referenceScope = _referenceValidator.BeginScope();

            if (!_referenceValidator.TryAddReference(source, reference, dependencies))
                throw SourceException.FromDiagnostics(diagnostics.ToReadOnlyList());

            TokenizedTemplate template = TokenizeSource(source, entryReader, reference);

            AppendUsings(template.Usings, usings);

            // Resolve inheritance before expanding includes, retaining ancestors in the active chain.
            BlockToken? unexpectedBlock = template.Extends is null && template.Blocks.Count > 0
                ? template.Blocks[0].Declaration
                : null;

            if (template.Extends is not null)
                template = ComposeInheritance(template, usings, dependencies);

            IReadOnlyList<Token> tokens = ComposeIncludes(template, usings, dependencies, unexpectedBlock);

            return new ComposedTemplate(tokens, usings);
        }

        private CompositionResult Compose(TemplateReference source, TextReader? entryReader)
        {
            HashSet<TemplateReference> dependencies = [];

            try
            {
                return new CompositionResult(ComposeSource(source, entryReader, null, dependencies), null, dependencies);
            }
            catch (SourceException exception)
            {
                return new CompositionResult(null, exception, [.. dependencies]);
            }
        }
        #endregion

        /// <summary>
        /// Composes a physical entry template and closes all sources opened by the factory before returning.
        /// </summary>
        public static CompositionResult Compose(string filePath, Func<SourceDocument, TextReader> sourceFactory, CSharpParseOptions? parseOptions = null, CancellationToken cancellationToken = default)
        {
            TemplateComposer composer = new(sourceFactory, new TemplateCompositionCache(), parseOptions, new DiagnosticBag(), cancellationToken);

            return composer.Compose(ResolveSource(filePath), null);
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
