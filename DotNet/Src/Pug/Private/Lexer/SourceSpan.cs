/********************************************************************************
* SourceSpan.cs                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Identifies a range in a Pug source document.
    /// </summary>
    internal readonly record struct SourceSpan(SourceDocument? Document, SourceLocation Start, SourceLocation End);
}
