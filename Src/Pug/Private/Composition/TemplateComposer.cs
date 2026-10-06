/********************************************************************************
* TemplateComposer.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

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
    /// Fragments containing literal includes are retained only within this composition.
    /// </remarks>
    internal sealed partial class TemplateComposer(TemplateCompositionCache compositionCache, Func<SourceDocument, TextReader> sourceFactory, CancellationToken cancellationToken)
    {
        #region Private
        // Fragments with direct or transitive literal includes are cached only for this composition.
        // Repeated references reuse their content, but the next composition must reopen literal sources.
        // Keeping these fragments out of the shared cache prevents stale literal content from being reused.
        private Dictionary<TemplateCacheKey, CompositionResult>? _fragments;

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
        private IReadOnlyList<Token> ComposeInheritance(TokenizedTemplate template, ISet<NameSyntax> usings, ISet<TemplateReference> dependencies)
        {
            InheritanceComposer composer = new();

            while (template.Extends is { } extends)
            {
                cancellationToken.ThrowIfCancellationRequested();

                composer.AddLayer(template.Body);

                TemplateReference parent = ResolveSource(extends.Value, extends);

                AddReference(parent, extends, dependencies);

                template = TokenizeSource(parent, null, extends);

                AppendUsings(template.Usings, usings);
            }

            return composer.Compose(template.Body);
        }

        /// <summary>
        /// Composes one independent zero-offset fragment and publishes it only after success.
        /// </summary>
        private CompositionResult ComposeFragment(TemplateReference source, IncludeToken reference, ISet<TemplateReference> dependencies)
        {
            cancellationToken.ThrowIfCancellationRequested();

            TemplateCacheKey cacheKey = new(source);

            CompositionResult? cached = _fragments is not null && _fragments.TryGetValue(cacheKey, out CompositionResult local)
                ? local
                : compositionCache.FindFragment(source);

            if (cached is { } fragment && CanReuseFragment(fragment))
            {
                dependencies.UnionWith(fragment.Dependencies);
                return fragment;
            }

            HashSet<TemplateReference> fragmentDependencies = [];

            try
            {
                CompositionResult result = new
                (
                    ComposeSource(source, null, reference, fragmentDependencies),
                    null,
                    fragmentDependencies
                );

                // Literal content must be opened again in the next top-level composition.
                if (result.Dependencies.Any(static dependency => dependency.IsLiteral))
                    (_fragments ??= [])[cacheKey] = result;
                else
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

            int referenceCheckpoint = _references.Count;

            try
            {
                AddReference(source, reference, dependencies);

                TokenizedTemplate template = TokenizeSource(source, entryReader, reference);

                AppendUsings(template.Usings, usings);

                // Resolve inheritance before expanding includes, retaining ancestors in the active chain.
                IReadOnlyList<Token> tokens = template.Body;

                if (template.Extends is not null)
                    tokens = ComposeInheritance(template, usings, dependencies);

                tokens = ComposeIncludes(tokens, usings, dependencies);

                return new ComposedTemplate(tokens, usings);
            }
            finally
            {
                RestoreReferences(referenceCheckpoint);
            }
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
        public static CompositionResult Compose(string filePath, Func<SourceDocument, TextReader> sourceFactory, CancellationToken cancellationToken = default)
        {
            TemplateComposer composer = new(new TemplateCompositionCache(), sourceFactory, cancellationToken);

            return composer.Compose(ResolveSource(filePath), null);
        }

        /// <summary>
        /// Composes a registered source, retaining dependencies on both success and failure.
        /// </summary>
        public static CompositionResult Compose(SourceDocument document, TemplateCompositionCache compositionCache, Func<SourceDocument, TextReader> sourceFactory, CancellationToken cancellationToken)
        {
            TemplateComposer composer = new(compositionCache, sourceFactory, cancellationToken);

            return composer.Compose(new TemplateReference(document), null);
        }

        /// <summary>
        /// Composes caller-owned template text and closes all included and extended sources before returning.
        /// </summary>
        public static CompositionResult Compose(TextReader sourceReader, Func<SourceDocument, TextReader> sourceFactory, SourceDocument? document = null, CancellationToken cancellationToken = default) =>
            Compose(sourceReader, new TemplateCompositionCache(), sourceFactory, document, cancellationToken);

        /// <summary>
        /// Composes caller-owned template text while caching its referenced sources and completed fragments.
        /// </summary>
        public static CompositionResult Compose
        (
            TextReader sourceReader,
            TemplateCompositionCache compositionCache,
            Func<SourceDocument, TextReader> sourceFactory,
            SourceDocument? document,
            CancellationToken cancellationToken
        )
        {
            TemplateComposer composer = new(compositionCache, sourceFactory, cancellationToken);

            return composer.Compose(new TemplateReference(document), sourceReader);
        }
    }
}
