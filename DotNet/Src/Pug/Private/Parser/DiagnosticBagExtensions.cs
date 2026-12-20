/********************************************************************************
* DiagnosticBagExtensions.cs                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Parser
{
    /// <summary>
    /// Extends <see cref="DiagnosticBag"/> to report syntax errors while parsing template tokens.
    /// </summary>
    internal static class DiagnosticBagExtensions
    {
        extension(DiagnosticBag self)
        {
            public void AddParserError(DiagnosticCode code, string message, SourceLocation? location = null, SourceDocument? document = null) =>
                self.AddError(DiagnosticOrigin.Parser, code, message, location, document);
        }
    }
}
