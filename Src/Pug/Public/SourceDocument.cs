/********************************************************************************
* SourceDocument.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug
{
    /// <summary>
    /// Identifies a Pug source document.
    /// </summary>
    /// <param name="Name">The machine-independent logical name displayed in diagnostics, such as a project-relative path.</param>
    /// <param name="FilePath">The optional physical file path used to locate the document.</param>
    public sealed record SourceDocument(string Name, string? FilePath = null);
}
