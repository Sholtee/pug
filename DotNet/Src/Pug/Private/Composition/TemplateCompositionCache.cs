/********************************************************************************
* TemplateCompositionCache.cs                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Pug.Composition
{
    /// <summary>
    /// Retains successful tokenization and composed fragments for a stable source snapshot.
    /// </summary>
    /// <remarks>
    /// Entries are keyed by normalized physical path and diagnostic document name. Sources without
    /// physical paths are not cached. The owner must keep referenced sources unchanged for the cache's
    /// lifetime; entries are never replaced or invalidated.
    /// Concurrent access is supported, but simultaneous misses may duplicate work. Callers must publish
    /// only successful tokenizations and completed fragments; this cache does not validate their contents.
    /// </remarks>
    internal sealed class TemplateCompositionCache
    {
        #region Private
        private readonly record struct TemplateCacheKey(SourcePathIdentity Identity, string? Name)
        {
            public TemplateCacheKey(TemplateReference source) : this(source.Identity, source.Document?.Name)
            {
            }
        }

        private readonly ConcurrentDictionary<TemplateCacheKey, TokenizedTemplate> _sources = new();

        private readonly ConcurrentDictionary<TemplateCacheKey, ComposedTemplate> _fragments = new();

        private static bool TryFindCore<T>(ConcurrentDictionary<TemplateCacheKey, T> store, TemplateReference reference, [NotNullWhen(true)] out T? result) where T : class
        {
            if (reference.Identity.FilePath is null)
            {
                result = null;
                return false;
            }

            return store.TryGetValue
            (
                new TemplateCacheKey(reference),
                out result
            );
        }

        private static void StoreCore<T>(ConcurrentDictionary<TemplateCacheKey, T> store, TemplateReference reference, T entity)
        {
            if (reference.Identity.FilePath is not null)
                store.TryAdd
                (
                    new TemplateCacheKey(reference),
                    entity
                );
        }
        #endregion

        /// <summary>
        /// Looks up a tokenized source by physical identity and diagnostic document name.
        /// </summary>
        /// <param name="reference">The source reference to look up.</param>
        /// <param name="source">The cached snapshot, or <see langword="null"/> when no entry exists.</param>
        /// <returns><see langword="true"/> when a snapshot is found; otherwise, <see langword="false"/>.</returns>
        public bool TryFindSource(TemplateReference reference, [NotNullWhen(true)] out TokenizedTemplate? source) => TryFindCore(_sources, reference, out source);

        /// <summary>
        /// Stores a successful tokenization, retaining any existing entry for the same key.
        /// </summary>
        /// <param name="reference">The source reference identifying the snapshot. Pathless sources are ignored.</param>
        /// <param name="source">The successful snapshot to share without modification.</param>
        public void StoreSource(TemplateReference reference, TokenizedTemplate source) => StoreCore(_sources, reference, source);

        /// <summary>
        /// Looks up a completed include fragment by physical identity and diagnostic document name.
        /// </summary>
        /// <param name="reference">The source reference to look up.</param>
        /// <param name="fragment">The cached fragment, or <see langword="null"/> when no entry exists.</param>
        /// <returns><see langword="true"/> when a fragment is found; otherwise, <see langword="false"/>.</returns>
        public bool TryFindFragment(TemplateReference reference, [NotNullWhen(true)] out ComposedTemplate? fragment) => TryFindCore(_fragments, reference, out fragment);

        /// <summary>
        /// Stores a completed include fragment, retaining any existing entry for the same key.
        /// </summary>
        /// <param name="reference">The source reference identifying the fragment. Pathless sources are ignored.</param>
        /// <param name="fragment">The successfully composed fragment, independent of its insertion location.</param>
        public void StoreFragment(TemplateReference reference, ComposedTemplate fragment) => StoreCore(_fragments, reference, fragment);
    }
}
