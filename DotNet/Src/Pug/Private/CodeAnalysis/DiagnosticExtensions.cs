/********************************************************************************
* DiagnosticExtensions.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;

namespace Pug.CodeAnalysis
{
    using Properties;

    /// <summary>
    /// Extends <see cref="Microsoft.CodeAnalysis.Diagnostic"/> to report C# diagnostics at template locations.
    /// </summary>
    internal static class DiagnosticExtensions
    {
        extension(RoslynDiagnostic diagnostic)
        {
            /// <summary>
            /// Gets the diagnostic offset within the parsed input, accounting for unexpected trailing tokens.
            /// </summary>
            public int GetSourceOffset(SyntaxNode node)
            {
                // CS1073 covers the parsed node, but describes the first skipped token.
                // For example, in "title extra", use offset 6 ("extra") instead of 0 ("title").
                // Other diagnostics must retain their own locations.
                if
                (
                    diagnostic.Id is "CS1073" &&
                    node
                        .GetTrailingTrivia()
                        .FirstOrDefault(static trivia => trivia.IsKind(SyntaxKind.SkippedTokensTrivia))
                        .GetStructure() is SkippedTokensTriviaSyntax skipped
                )
                    return skipped.Tokens[0].SpanStart;

                return diagnostic.Location.SourceSpan.Start;
            }

            /// <summary>
            /// Preserves Roslyn's identifier, localized message, and severity at a template location.
            /// </summary>
            public Diagnostic ToPugDiagnostic(DiagnosticOrigin origin, SourceLocation? location, SourceDocument? document) => new
            (
                diagnostic.Id,
                diagnostic.GetMessage(Resources.Culture),
                (DiagnosticSeverity) diagnostic.Severity,
                location,
                document
            )
            {
                Origin = origin
            };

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
