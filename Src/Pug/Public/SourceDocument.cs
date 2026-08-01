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
    /// <param name="Name">The name displayed in diagnostics.</param>
    /// <param name="FilePath">The optional physical file path used to locate the document.</param>
    public sealed record SourceDocument(string Name, string? FilePath = null);
}
