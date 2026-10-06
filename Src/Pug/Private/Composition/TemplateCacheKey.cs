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
    internal readonly record struct TemplateCacheKey(SourcePathIdentity Identity, string? Name)
    {
        public TemplateCacheKey(TemplateReference source) : this(source.Identity, source.Document?.Name)
        {
        }
    }
}
