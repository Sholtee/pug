/********************************************************************************
* SourceSpan.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Identifies a range in a PUG source document.
    /// </summary>
    internal readonly record struct SourceSpan(SourceDocument? Document, SourceLocation Start, SourceLocation End);
}
