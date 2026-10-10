/********************************************************************************
* DiagnosticBagExtensions.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    internal static class DiagnosticBagExtensions
    {
        extension(DiagnosticBag self)
        {
            public void AddLexerError(string message, SourceLocation? location = null, SourceDocument? document = null) =>
                self.AddError(SourceDiagnosticOrigin.Lexer, message, location, document);
        }
    }
}
