/********************************************************************************
* DiagnosticBagExtensions.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Parser
{
    internal static class DiagnosticBagExtensions
    {
        extension(DiagnosticBag self)
        {
            public void AddParserError(DiagnosticCode code, string message, SourceLocation? location = null, SourceDocument? document = null) =>
                self.AddError(DiagnosticOrigin.Parser, code, message, location, document);
        }
    }
}
