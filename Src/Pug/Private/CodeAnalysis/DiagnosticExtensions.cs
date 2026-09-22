/********************************************************************************
* DiagnosticExtensions.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;

namespace Pug.CodeAnalysis
{
    /// <summary>
    /// Provides transformations for Roslyn diagnostics.
    /// </summary>
    internal static class DiagnosticExtensions
    {
        extension(Diagnostic diagnostic)
        {
            /// <summary>
            /// Creates an equivalent diagnostic with the specified primary location.
            /// </summary>
            /// <param name="location">The replacement primary location.</param>
            /// <returns>A diagnostic containing the original metadata and the replacement location.</returns>
            public Diagnostic WithLocation(Location location) => Diagnostic.Create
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
