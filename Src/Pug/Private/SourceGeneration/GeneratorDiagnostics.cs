/********************************************************************************
* GeneratorDiagnostics.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;

namespace Pug.SourceGeneration
{
    using Properties;

    /// <summary>
    /// Defines diagnostics produced by source-generation orchestration.
    /// </summary>
    internal static class GeneratorDiagnostics
    {
        private static DiagnosticDescriptor CreateDescriptor(string id, string messageResourceName) => new
        (
            id,
            new LocalizableResourceString(nameof(Resources.SourceGenerator_DiagnosticTitle), Resources.ResourceManager, typeof(Resources)),
            new LocalizableResourceString(messageResourceName, Resources.ResourceManager, typeof(Resources)),
            "Pug.SourceGeneration",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true
        );

        public static DiagnosticDescriptor InvalidDeclaration { get; } = CreateDescriptor("PUG001", nameof(Resources.SourceGenerator_DiagnosticMessage));

        public static DiagnosticDescriptor MissingInput { get; } = CreateDescriptor("PUG002", nameof(Resources.SourceGenerator_MissingInput));

        public static DiagnosticDescriptor TemplateFailure { get; } = CreateDescriptor("PUG003", nameof(Resources.SourceGenerator_DiagnosticMessage));

        public static DiagnosticDescriptor InvalidConfiguration { get; } = CreateDescriptor("PUG004", nameof(Resources.SourceGenerator_DiagnosticMessage));

        public static DiagnosticDescriptor DuplicateExport { get; } = CreateDescriptor("PUG005", nameof(Resources.SourceGenerator_DuplicateExport));
    }
}
