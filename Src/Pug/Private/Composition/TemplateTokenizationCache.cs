/********************************************************************************
* TemplateTokenizationCache.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Concurrent;

namespace Pug.Composition
{
    /// <summary>
    /// Retains successful tokenization of referenced sources for a stable source snapshot.
    /// </summary>
    internal sealed class TemplateTokenizationCache
    {
        private readonly record struct CacheKey(TemplateSourceIdentity Identity, string? Name)
        {
            public CacheKey(TemplateSource source) : this(source.Identity, source.Document?.Name)
            {
            }
        }

        private readonly ConcurrentDictionary<CacheKey, TokenizedTemplate> _sources = new();

        // Include the diagnostic name so one path cannot reuse tokens carrying a different source mapping.
        public TokenizedTemplate? FindSource(TemplateSource source) => _sources.TryGetValue(new CacheKey(source), out TokenizedTemplate? tokenizedTemplate) ? tokenizedTemplate : null;

        // Concurrent misses may duplicate work; the first completed result remains cached.
        public void StoreSource(TemplateSource source, TokenizedTemplate tokenizedTemplate) => _sources.TryAdd(new CacheKey(source), tokenizedTemplate);
    }
}
