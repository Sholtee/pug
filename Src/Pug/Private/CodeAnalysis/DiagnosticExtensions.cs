/********************************************************************************
* DiagnosticExtensions.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;

namespace Pug.CodeAnalysis
{
    /// <summary>
    /// Provides transformations for Roslyn diagnostics.
    /// </summary>
    internal static class DiagnosticExtensions
    {
        extension(RoslynDiagnostic diagnostic)
        {
            /// <summary>
            /// Creates an equivalent diagnostic with the specified primary location.
            /// </summary>
            /// <param name="location">The replacement primary location.</param>
            /// <returns>A diagnostic containing the original metadata and the replacement location.</returns>
            public RoslynDiagnostic WithLocation(Location location) => RoslynDiagnostic.Create
            (
                diagnostic.Id,
                diagnostic.Descriptor.Category,
                diagnostic.GetMessage(),
                diagnostic.Severity,
                diagnostic.DefaultSeverity,
                diagnostic.Descriptor.IsEnabledByDefault,
                diagnostic.WarningLevel,
                diagnostic.IsSuppressed,
                diagnostic.Descriptor.Title,
                diagnostic.Descriptor.Description,
                diagnostic.Descriptor.HelpLinkUri,
                location,
                diagnostic.AdditionalLocations,
                diagnostic.Descriptor.CustomTags,
                diagnostic.Properties
            );
        }
    }
}
