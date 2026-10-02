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
    internal sealed class TemplateSource(SourceDocument? document)
    {
        public TemplateSourceIdentity Identity { get; } = new(document?.FilePath);

        public SourceDocument? Document { get; } = document;
    }
}
