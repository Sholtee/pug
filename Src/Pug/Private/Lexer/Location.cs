/********************************************************************************
* Location.cs                                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Identifies a one-based position in a Pug source document.
    /// </summary>
    internal readonly record struct Location(int Line, int Column);
}
