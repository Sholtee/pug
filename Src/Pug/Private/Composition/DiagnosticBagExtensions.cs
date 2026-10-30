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
            public void AddCompositionError(DiagnosticCode code, string message, SourceLocation? location = null, SourceDocument? document = null) =>
                self.AddError(DiagnosticOrigin.Composition, code, message, location, document);
        }
    }
}
