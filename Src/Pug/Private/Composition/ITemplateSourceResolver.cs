/********************************************************************************
* ITemplateSourceResolver.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Resolves entry and referenced Pug template sources.
    /// </summary>
    internal interface ITemplateSourceResolver
    {
        /// <summary>
        /// Resolves an entry template reference.
        /// </summary>
        /// <param name="reference">The entry template reference.</param>
        /// <returns>The resolved template source. The caller is responsible for disposing it.</returns>
        ResolvedTemplateSource ResolveEntry(string reference);

        /// <summary>
        /// Resolves a template reference relative to another source document.
        /// </summary>
        /// <param name="reference">The referenced template.</param>
        /// <param name="referringDocument">The source document containing the reference, if known.</param>
        /// <returns>The resolved template source. The caller is responsible for disposing it.</returns>
        /// <exception cref="TemplateSourceResolutionException">The referenced source could not be resolved.</exception>
        ResolvedTemplateSource Resolve(string reference, SourceDocument? referringDocument);
    }
}
