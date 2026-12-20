/********************************************************************************
* DiagnosticBagExtensions.cs                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Composition
{
    /// <summary>
    /// Extends <see cref="DiagnosticBag"/> to report problems while composing templates.
    /// </summary>
    internal static class DiagnosticBagExtensions
    {
        extension(DiagnosticBag self)
        {
            public void AddCompositionError(DiagnosticCode code, string message, SourceLocation? location = null, SourceDocument? document = null) =>
                self.AddError(DiagnosticOrigin.Composition, code, message, location, document);
        }
    }
}
