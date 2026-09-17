/********************************************************************************
* GeneratorOptions.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Pug.SourceGeneration
{
    using Microsoft.CodeAnalysis;
    using Properties;

    internal sealed record GeneratorOptions : CodeGenerationOptions, IHasErrorDiagnostic
    {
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

        public Diagnostic? ErrorDiagnostic { get; init; }

        /// <summary>
        /// Indicates whether the generator options are valid.
        /// </summary>
        [MemberNotNullWhen(true, nameof(ProjectDirectory))]
        [MemberNotNullWhen(false, nameof(ErrorDiagnostic))]
        public bool IsValid => ErrorDiagnostic is null;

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
                    ErrorDiagnostic = Diagnostic.Create(GeneratorDiagnostics.InvalidConfiguration, null, DiagnosticSeverity.Error, null, null, exception.Message)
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
        public static IncrementalValueProvider<GeneratorOptions> ReadAll(IncrementalGeneratorInitializationContext context) => context.AnalyzerConfigOptionsProvider.Select
        (
            static (provider, _) => FromAnalyzerConfigOptions(provider.GlobalOptions)
        );
    }
}
