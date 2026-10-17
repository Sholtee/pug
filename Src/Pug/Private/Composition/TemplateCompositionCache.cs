/********************************************************************************
* TemplateCompositionCache.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Pug.Composition
{
    /// <summary>
    /// Retains successful tokenization and composed fragments for a stable source snapshot.
    /// </summary>
    internal sealed class TemplateCompositionCache
    {
        private readonly record struct TemplateCacheKey(SourcePathIdentity Identity, string? Name)
        {
            public TemplateCacheKey(TemplateReference source) : this(source.Identity, source.Document?.Name)
            {
            }
        }

        private readonly ConcurrentDictionary<TemplateCacheKey, TokenizedTemplate> _sources = new();

        private readonly ConcurrentDictionary<TemplateCacheKey, ComposedTemplate> _fragments = new();

        public bool TryFindSource(TemplateReference source, [NotNullWhen(true)] out TokenizedTemplate? template) => _sources.TryGetValue(new TemplateCacheKey(source), out template);

        public void StoreSource(TemplateReference source, TokenizedTemplate template) => _sources.TryAdd(new TemplateCacheKey(source), template);

        public bool TryFindFragment(TemplateReference source, [NotNullWhen(true)] out ComposedTemplate? result) => _fragments.TryGetValue(new TemplateCacheKey(source), out result);

        // Concurrent misses may duplicate work; only successfully completed fragments are published.
        public void StoreFragment(TemplateReference source, ComposedTemplate result) => _fragments.TryAdd(new TemplateCacheKey(source), result);
    }
}
