/********************************************************************************
* LexerException.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug
{
    /// <summary>
    /// Represents an error detected while lexing a Pug source document.
    /// </summary>
    /// <param name="message">The message describing the error.</param>
    /// <param name="location">The source location at which the error was detected.</param>
    /// <param name="document">The source document containing the error, if known.</param>
    public sealed class LexerException(string message, SourceLocation location, SourceDocument? document) : SourceException(message, location, document);
}
