/********************************************************************************
* TemplateComposer.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Coordinates source loading, inheritance, and includes into a complete token sequence and namespace list.
    /// </summary>
    /// <remarks>
    /// Caches retain different stages of processing with different lifetimes:
    /// <code>
    /// | Cache             | Stores                                    | Lifetime                                       | Avoids                              |
    /// |-------------------|-------------------------------------------|------------------------------------------------|-------------------------------------|
    /// | tokenizationCache | Source tokens before inheritance/includes | Compiler lifetime or one generation iteration  | Reopening and lexing shared sources |
    /// | _fragments        | Fully composed tokens and imports         | One top-level composition                      | Recomposing repeated includes       |
    /// </code>
    /// </remarks>
    internal sealed partial class TemplateComposer(TemplateTokenizationCache tokenizationCache, Func<SourceDocument, TextReader> sourceFactory, Action<SourceDocument>? sourceObserved, CancellationToken cancellationToken)
    {
        #region Private
        /// <summary>
        /// Stores a completed fragment and the active reference context in which its traversal succeeded.
        /// </summary>
        /// <param name="Template">The completed fragment.</param>
        /// <param name="ReferenceContext">The active references immediately before the fragment was entered.</param>
        /// <example>
        /// If D extends B, B extends A, and B's replaceable block includes D, composing D can succeed because
        /// D replaces that include before expansion. The cached D fragment must not be reused later while B is
        /// active because traversing D's inheritance would then close the cycle B -&gt; A -&gt; D -&gt; B.
        /// </example>
        private sealed record CachedFragment(ComposedTemplate Template, IReadOnlyList<TemplateSourceIdentity> ReferenceContext);

        private readonly Dictionary<TemplateCacheKey, CachedFragment> _fragments = [];

        /// <summary>
        /// Appends unique namespace imports while preserving their source order.
        /// </summary>
        private static void AppendUsings(IEnumerable<NameSyntax> source, KeyedList<string, NameSyntax> output)
        {
            foreach (NameSyntax @using in source)
                if (!output.Contains(@using.ToFullString()))
                    output.Add(@using);
        }

        /// <summary>
        /// Applies inheritance at zero indentation before expanding surviving includes.
        /// </summary>
        private IReadOnlyList<Token> ComposeInheritance(TokenizedTemplate template, KeyedList<string, NameSyntax> usings)
        {
            InheritanceComposer composer = new();

            while (template.Extends is { } extends)
            {
                composer.AddLayer(template.Body);

                TemplateSource parent = ResolveSource(extends.Value, extends);

                AddReference(parent, extends);

                template = TokenizeSource(parent, null, extends);

                AppendUsings(template.Usings, usings);
            }

            return composer.Compose(template.Body);
        }

        /// <summary>
        /// Composes one independent zero-offset fragment and publishes it only after success.
        /// </summary>
        private ComposedTemplate ComposeFragment(TemplateSource source, TextReader? entryReader, KeywordValueToken? reference)
        {
            TemplateCacheKey cacheKey = new(source);

            int referenceCheckpoint = _references.Count;

            if (reference is not null && _fragments.TryGetValue(cacheKey, out CachedFragment? cached) && MatchesReferenceContext(cached.ReferenceContext))
                return cached.Template;

            AddReference(source, reference);

            try
            {
                TokenizedTemplate template = TokenizeSource(source, entryReader, reference);

                KeyedList<string, NameSyntax> usings = new(static @using => @using.ToFullString(), StringComparer.Ordinal);

                AppendUsings(template.Usings, usings);

                // Inheritance decides which block bodies survive before their includes can open sources.
                // Parent references remain active during expansion, preserving mixed include/extends cycles.
                IReadOnlyList<Token> tokens = ComposeIncludes
                (
                    template.Extends is null
                        ? template.Body
                        : ComposeInheritance(template, usings),
                    usings
                );

                ComposedTemplate result = new(tokens, usings);

                if (reference is not null)
                    _fragments[cacheKey] = new CachedFragment(result, CaptureReferenceContext(referenceCheckpoint));

                return result;
            }
            finally
            {
                RestoreReferences(referenceCheckpoint);
            }
        }
        #endregion

        /// <summary>
        /// Composes a physical entry template and closes all sources opened by the factory before returning.
        /// </summary>
        public static ComposedTemplate Compose(string filePath, Func<SourceDocument, TextReader> sourceFactory, CancellationToken cancellationToken = default)
        {
            TemplateComposer composer = new(new TemplateTokenizationCache(), sourceFactory, null, cancellationToken);

            return composer.ComposeFragment
            (
                ResolveSource(filePath),
                null,
                null
            );
        }

        /// <summary>
        /// Composes a registered source while caching its referenced sources for the supplied snapshot.
        /// </summary>
        public static ComposedTemplate Compose
        (
            SourceDocument document,
            TemplateTokenizationCache tokenizationCache,
            Func<SourceDocument, TextReader> sourceFactory,
            Action<SourceDocument> sourceObserved,
            CancellationToken cancellationToken
        )
        {
            TemplateComposer composer = new(tokenizationCache, sourceFactory, sourceObserved, cancellationToken);

            return composer.ComposeFragment
            (
                new TemplateSource(document),
                null,
                null
            );
        }

        /// <summary>
        /// Composes caller-owned template text and closes all included and extended sources before returning.
        /// </summary>
        public static ComposedTemplate Compose(TextReader sourceReader, Func<SourceDocument, TextReader> sourceFactory, SourceDocument? document = null, CancellationToken cancellationToken = default) =>
            Compose(sourceReader, new TemplateTokenizationCache(), sourceFactory, document, cancellationToken);

        /// <summary>
        /// Composes caller-owned template text while caching its referenced sources.
        /// </summary>
        public static ComposedTemplate Compose
        (
            TextReader sourceReader,
            TemplateTokenizationCache tokenizationCache,
            Func<SourceDocument, TextReader> sourceFactory,
            SourceDocument? document,
            CancellationToken cancellationToken
        )
        {
            TemplateComposer composer = new(tokenizationCache, sourceFactory, null, cancellationToken);

            return composer.ComposeFragment
            (
                new TemplateSource(document),
                sourceReader,
                null
            );
        }
    }
}
