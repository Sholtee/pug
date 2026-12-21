/********************************************************************************
* DiagnosticBagExtensions.cs                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.ASTLowerer
{
    /// <summary>
    /// Extends <see cref="DiagnosticBag"/> to report errors while lowering a template to C#.
    /// </summary>
    internal static class DiagnosticBagExtensions
    {
        extension(DiagnosticBag self)
        {
            public void AddLoweringError(DiagnosticCode code, string message, SourceLocation? location = null, SourceDocument? document = null) =>
                self.AddError(DiagnosticOrigin.Lowering, code, message, location, document);
        }
    }
}
