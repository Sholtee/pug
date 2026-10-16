/********************************************************************************
* DiagnosticBagExtensions.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Composition
{
    internal static class DiagnosticBagExtensions
    {
        extension(DiagnosticBag self)
        {
            public void AddCompositionError(string message, SourceLocation? location = null, SourceDocument? document = null) => self.Add
            (
                new SourceDiagnostic(message, SourceDiagnosticSeverity.Error, location, document)
                {
                    Origin = SourceDiagnosticOrigin.Composition
                }
            );
        }
    }
}
