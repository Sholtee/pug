/********************************************************************************
* DiagnosticBagExtensions.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Composition
{
    internal static class DiagnosticBagExtensions
    {
        extension(DiagnosticBag self)
        {
            public void AddCompositionError(string message, SourceLocation? location = null, SourceDocument? document = null, Exception? cause = null) => self.Add
            (
                new SourceDiagnostic
                {
                    Message = message,
                    Severity = SourceDiagnosticSeverity.Error,
                    Location = location,
                    Document = document,
                    Origin = SourceDiagnosticOrigin.Composition,
                    Cause = cause
                }
            );
        }
    }
}
