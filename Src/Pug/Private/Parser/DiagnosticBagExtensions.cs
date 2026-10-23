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
            public void AddParserError(string message, SourceLocation? location = null, SourceDocument? document = null) =>
                self.AddError(SourceDiagnosticOrigin.Parser, message, location, document);
        }
    }
}
