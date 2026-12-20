/********************************************************************************
* GeneratorOptions.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration
{
    using Properties;

    internal sealed record GeneratorOptions : CodeGenerationOptions, IHasDiagnostics
    {
        /// <summary>
        /// The project directory provided by MSBuild. 
        /// </summary>
        public string? ProjectDirectory
        {
            get;
            init
            {
                if (value is not { Length: > 0 } || !Path.IsPathRooted(value))
                    throw new ArgumentException(Resources.SourceGenerator_InvalidProjectDirectory, nameof(value));

                field = value;
            }
        }

        /// <inheritdoc/>
        public IReadOnlyCollection<RoslynDiagnostic>? Diagnostics { get; init; }

        /// <summary>
        /// Indicates whether the generator options are valid.
        /// </summary>
        [MemberNotNullWhen(true, nameof(ProjectDirectory))]
        [MemberNotNullWhen(false, nameof(Diagnostics))]
        public override bool IsValid => base.IsValid && Diagnostics is null;

        /// <summary>
        /// Creates options from the global analyzer configuration populated by MSBuild
        /// <c>CompilerVisibleProperty</c> items.
        /// </summary>
        public static GeneratorOptions FromAnalyzerConfigOptions(AnalyzerConfigOptions options)
        {
            try
            {
                return new GeneratorOptions
                {

                    InternalVariableNamePrefix = GetString("PugInternalVariableNamePrefix", DefaultInternalVariableNamePrefix),
                    ProjectDirectory = GetString("MSBuildProjectDirectory", string.Empty)
                };
            }
            catch (ArgumentException exception)
            {
                return new GeneratorOptions
                {
                    Diagnostics =
                    [
                        RoslynDiagnostic.Create(GeneratorDiagnostics.InvalidConfiguration, null, RoslynDiagnosticSeverity.Error, null, null, exception.Message)
                    ]
                };
            }

            string GetString(string propertyName, string defaultValue) => options.TryGetValue($"build_property.{propertyName}", out string? value) && value?.Length > 0
                ? value
                : defaultValue;
        }

        /// <summary>
        /// Creates an incremental provider for options from the global analyzer configuration.
        /// </summary>
        /// <param name="context">The generator initialization context.</param>
        /// <returns>
        /// Options for the current compilation, including a stored diagnostic for invalid
        /// configuration that is reported during source output.
        /// </returns>
        public static IncrementalValueProvider<GeneratorOptions> CreateProvider(IncrementalGeneratorInitializationContext context) => context.AnalyzerConfigOptionsProvider.Select
        (
            static (provider, _) => FromAnalyzerConfigOptions(provider.GlobalOptions)
        );
    }
}
