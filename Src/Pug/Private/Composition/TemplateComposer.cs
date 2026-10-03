/********************************************************************************
* TemplateComposer.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Exceptions;
    using Lexer;
    using Properties;

    /// <summary>
    /// Coordinates source loading, inheritance, and includes into a complete token sequence and namespace list.
    /// </summary>
    /// <remarks>Owns dependency observation, the active reference chain, and completed fragments for one composition.</remarks>
    internal sealed class TemplateComposer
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
        private sealed record CachedFragment(ComposedTemplate Template, IReadOnlyList<TemplateSourceIdentity> ReferenceContext)
        {
            /// <summary>
            /// Determines whether this fragment was completed with the current active reference context.
            /// </summary>
            public bool CanReuse(IReadOnlyList<TemplateSource> references)
            {
                if (ReferenceContext.Count != references.Count)
                    return false;

                for (int index = 0; index < references.Count; index++)
                {
                    TemplateSourceIdentity
                        cachedIdentity = ReferenceContext[index],
                        activeIdentity = references[index].Identity;

                    if (cachedIdentity.FilePath is null ? activeIdentity.FilePath is not null : !cachedIdentity.Equals(activeIdentity))
                        return false;
                }

                return true;
            }
        }

        private readonly Dictionary<TemplateCacheKey, CachedFragment> _fragments;

        private readonly KeyedList<TemplateSourceIdentity, TemplateSource> _references;

        private readonly TemplateSourceLoader _sourceLoader;

        private readonly IncludeComposer _includeComposer;

        private readonly Action<SourceDocument>? _sourceObserved;

        /// <summary>
        /// Appends unique namespace imports while preserving their source order.
        /// </summary>
        private static void AppendUsings(IEnumerable<NameSyntax> source, KeyedList<string, NameSyntax> output)
        {
            foreach (NameSyntax @using in source)
                if (!output.Contains(@using.ToFullString()))
                    output.Add(@using);
        }

        private TemplateComposer(TemplateTokenizationCache tokenizationCache, Func<SourceDocument, TextReader> sourceFactory, Action<SourceDocument>? sourceObserved, CancellationToken cancellationToken)
        {
            _sourceLoader = new TemplateSourceLoader(tokenizationCache, sourceFactory, cancellationToken);
            _includeComposer = new IncludeComposer(ComposeInclude, OpenLiteralInclude, cancellationToken);
            _references = new KeyedList<TemplateSourceIdentity, TemplateSource>(static source => source.Identity);
            _fragments = new Dictionary<TemplateCacheKey, CachedFragment>();
            _sourceObserved = sourceObserved;
        }

        /// <summary>
        /// Observes a source and adds it to the active reference chain after checking for cycles.
        /// </summary>
        private void AddReference(TemplateSource source, KeywordValueToken? reference)
        {
            // Observe before validation/opening so failures retain dependency fingerprints. Observation
            // belongs to traversal rather than loading, since cached tokenization also represents a dependency.
            _sourceObserved?.Invoke(source.Document!);

            if (_references.Contains(source.Identity))
                throw CreateCircularReferenceException(reference!, source);

            _references.Add(source);
        }

        /// <summary>
        /// Creates a source exception describing the active circular reference chain.
        /// </summary>
        private SourceException CreateCircularReferenceException(KeywordValueToken reference, TemplateSource source)
        {
            const string c_arrow = " -> ";

            StringBuilder referenceChain = new();

            for (int index = _references.IndexOfKey(source.Identity); index < _references.Count; index++)
            {
                if (referenceChain.Length > 0)
                    referenceChain.Append(c_arrow);

                TemplateSource referencedSource = _references[index];
                referenceChain.Append(referencedSource.Document?.Name ?? referencedSource.Identity.FilePath);
            }

            referenceChain
                .Append(c_arrow)
                .Append(source.Document?.Name ?? source.Identity.FilePath);

            return new SourceException
            (
                string.Format
                (
                    Resources.Culture,
                    Resources.TemplateTokenReader_CircularReference,
                    referenceChain
                ),
                reference.SourceSpan.Start,
                reference.SourceSpan.Document
            );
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

                TemplateSource parent = TemplateSourceLoader.Resolve(extends.Value, extends);

                AddReference(parent, extends);

                template = _sourceLoader.Tokenize(parent, null, extends);

                AppendUsings(template.Usings, usings);
            }

            return composer.Compose(template.Body);
        }

        /// <summary>
        /// Routes an ordinary include through the same recursive composition and fragment cache.
        /// </summary>
        private ComposedTemplate ComposeInclude(IncludeToken include) =>
            ComposeFragment(TemplateSourceLoader.Resolve(include.Value, include), null, include);

        /// <summary>
        /// Observes a literal dependency and transfers its reader to the include composer.
        /// </summary>
        private SourceReader OpenLiteralInclude(IncludePathToken include)
        {
            TemplateSource source = TemplateSourceLoader.Resolve(include.Value, include);

            // Literal includes cannot recurse because their content is never lexed as PUG. Observe them
            // before opening for failure fingerprints, but do not enter them in the active reference chain.
            _sourceObserved?.Invoke(source.Document!);

            return _sourceLoader.Open(source, include);
        }

        /// <summary>
        /// Composes one independent zero-offset fragment and publishes it only after success.
        /// </summary>
        private ComposedTemplate ComposeFragment(TemplateSource source, TextReader? entryReader, KeywordValueToken? reference)
        {
            TemplateCacheKey cacheKey = new(source);
            int referenceCheckpoint = _references.Count;

            if (reference is not null && _fragments.TryGetValue(cacheKey, out CachedFragment? cached) && cached.CanReuse(_references))
                return cached.Template;

            AddReference(source, reference);

            try
            {
                TokenizedTemplate template = _sourceLoader.Tokenize(source, entryReader, reference);

                KeyedList<string, NameSyntax> usings = new(static @using => @using.ToFullString(), StringComparer.Ordinal);

                AppendUsings(template.Usings, usings);

                // Inheritance decides which block bodies survive before include callbacks may open sources.
                // Parent references remain active during expansion, preserving mixed include/extends cycles.
                IReadOnlyList<Token> tokens = _includeComposer.Compose
                (
                    template.Extends is null
                        ? template.Body
                        : ComposeInheritance(template, usings),
                    usings
                );

                ComposedTemplate result = new(tokens, usings);

                if (reference is not null)
                {
                    TemplateSourceIdentity[] referenceContext = new TemplateSourceIdentity[referenceCheckpoint];

                    for (int index = 0; index < referenceCheckpoint; index++)
                        referenceContext[index] = _references[index].Identity;

                    _fragments[cacheKey] = new CachedFragment(result, referenceContext);
                }

                return result;
            }
            finally
            {
                // A fragment may enter several inheritance ancestors before an include fails. Restore the
                // entire branch so subsequent sibling includes start with their caller's reference context.
                while (_references.Count > referenceCheckpoint)
                    _references.RemoveAt(_references.Count - 1);
            }
        }
        #endregion

        /// <summary>
        /// Composes a physical entry template and closes all sources opened by the factory before returning.
        /// </summary>
        public static ComposedTemplate Compose(string filePath, Func<SourceDocument, TextReader> sourceFactory, CancellationToken cancellationToken = default)
        {
            TemplateComposer composer = new(new TemplateTokenizationCache(), sourceFactory, null, cancellationToken);

            return composer.ComposeFragment(TemplateSourceLoader.Resolve(filePath), null, null);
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

            return composer.ComposeFragment(new TemplateSource(document), null, null);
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

            return composer.ComposeFragment(new TemplateSource(document), sourceReader, null);
        }
    }
}
