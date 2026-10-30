/********************************************************************************
* GeneratorDiagnostics.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;

using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration
{
    using Properties;

    /// <summary>
    /// Defines diagnostics produced by source-generation orchestration.
    /// </summary>
    internal static class GeneratorDiagnostics
    {
        private static DiagnosticDescriptor CreateDescriptor(DiagnosticCode code, string messageResourceName) => new
        (
            code.ToCode(),
            new LocalizableResourceString(nameof(Resources.SourceGenerator_DiagnosticTitle), Resources.ResourceManager, typeof(Resources)),
            new LocalizableResourceString(messageResourceName, Resources.ResourceManager, typeof(Resources)),
            "Pug.SourceGeneration",
            RoslynDiagnosticSeverity.Error,
            isEnabledByDefault: true
        );

        public static DiagnosticDescriptor InvalidDeclaration { get; } = CreateDescriptor(DiagnosticCode.InvalidDeclaration, nameof(Resources.SourceGenerator_DiagnosticMessage));

        public static DiagnosticDescriptor MissingInput { get; } = CreateDescriptor(DiagnosticCode.MissingInput, nameof(Resources.SourceGenerator_MissingInput));

        public static DiagnosticDescriptor TemplateFailure { get; } = CreateDescriptor(DiagnosticCode.TemplateFailure, nameof(Resources.SourceGenerator_DiagnosticMessage));

        public static DiagnosticDescriptor InvalidConfiguration { get; } = CreateDescriptor(DiagnosticCode.InvalidConfiguration, nameof(Resources.SourceGenerator_DiagnosticMessage));

        public static DiagnosticDescriptor DuplicateExport { get; } = CreateDescriptor(DiagnosticCode.DuplicateExport, nameof(Resources.SourceGenerator_DuplicateExport));
    }
}
