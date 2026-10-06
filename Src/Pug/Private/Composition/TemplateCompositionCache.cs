/********************************************************************************
* TemplateCompositionCache.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Concurrent;

namespace Pug.Composition
{
    /// <summary>
    /// Retains successful tokenization and composed fragments for a stable source snapshot.
    /// </summary>
    internal sealed class TemplateCompositionCache
    {
        private readonly ConcurrentDictionary<TemplateCacheKey, TokenizedTemplate> _sources = new();

        private readonly ConcurrentDictionary<TemplateCacheKey, CompositionResult> _fragments = new();

        public TokenizedTemplate? FindSource(TemplateReference source) => _sources.TryGetValue(new TemplateCacheKey(source), out TokenizedTemplate template) ? template : null;

        public void StoreSource(TemplateReference source, TokenizedTemplate template) => _sources.TryAdd(new TemplateCacheKey(source), template);

        public CompositionResult? FindFragment(TemplateReference source) => _fragments.TryGetValue(new TemplateCacheKey(source), out CompositionResult result) ? result : null;

        // Concurrent misses may duplicate work; only successfully completed fragments are published.
        public void StoreFragment(TemplateReference source, CompositionResult result) => _fragments.TryAdd(new TemplateCacheKey(source), result);
    }
}
