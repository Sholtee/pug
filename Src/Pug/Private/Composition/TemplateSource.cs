/********************************************************************************
* TemplateSource.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Composition
{
    /// <summary>
    /// Associates a resolved template identity with its diagnostic document.
    /// </summary>
    internal sealed record TemplateSource(TemplateSourceIdentity Identity, SourceDocument? Document)
    {
        public TemplateSource(SourceDocument? document) : this(new TemplateSourceIdentity(document), document)
        {
        }
    }
}
