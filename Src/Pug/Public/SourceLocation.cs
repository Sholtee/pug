/********************************************************************************
* SourceLocation.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug
{
    /// <summary>
    /// Identifies a one-based position in a Pug source document.
    /// </summary>
    /// <param name="Line">The one-based line number.</param>
    /// <param name="Column">The one-based column number.</param>
    public readonly record struct SourceLocation(int Line, int Column);
}
