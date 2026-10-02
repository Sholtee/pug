/********************************************************************************
* TemplateCacheKey.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Composition
{
    /// <summary>
    /// Identifies a cached source by its normalized path identity and diagnostic name.
    /// </summary>
    internal readonly record struct TemplateCacheKey(TemplateSourceIdentity Identity, string? Name)
    {
        public TemplateCacheKey(TemplateSource source) : this(source.Identity, source.Document?.Name)
        {
        }
    }
}
