/********************************************************************************
* GeneratorOptions.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration
{
    using Properties;

    /// <summary>
    /// Holds the generator settings supplied by MSBuild and their configuration diagnostics.
    /// </summary>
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
        public bool IsValid => Diagnostics is null && ProjectDirectory is not null;

        /// <summary>
        /// Creates options from the global analyzer configuration populated by MSBuild
        /// <c>CompilerVisibleProperty</c> items.
        /// </summary>
        public static GeneratorOptions FromAnalyzerConfigOptions(AnalyzerConfigOptions options)
        {
            GeneratorOptions result = new();
            List<RoslynDiagnostic>? diagnostics = null;

            SetOption
            (
                "PugMaxInheritanceExpansionTokens",
                static (current, value) => current with
                {
                    MaxInheritanceExpansionTokens = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int limit)
                        ? limit
                        : throw new ArgumentException(Resources.SourceGenerator_InvalidMaxInheritanceExpansionTokens, nameof(options))
                }
            );
            SetOption
            (
                "PugInternalVariableNamePrefix",
                static (current, value) => current with
                {
                    InternalVariableNamePrefix = value
                }
            );
            SetOption
            (
                "MSBuildProjectDirectory",
                static (current, value) => current with
                {
                    ProjectDirectory = value
                },
                defaultValue: string.Empty
            );

            return diagnostics is null ? result : result with { Diagnostics = diagnostics };

            void SetOption(string propertyName, Func<GeneratorOptions, string, GeneratorOptions> setter, string? defaultValue = null)
            {
                try
                {
                    if (!options.TryGetValue($"build_property.{propertyName}", out string? value) || value is not { Length: > 0 })
                        value = defaultValue;

                    if (value is not null)
                        result = setter(result, value);
                }
                catch (ArgumentException exception)
                {
                    (diagnostics ??= []).Add
                    (
                        RoslynDiagnostic.Create(GeneratorDiagnostics.InvalidConfiguration, null, RoslynDiagnosticSeverity.Error, null, null, exception.Message)
                    );
                }
            }
        }

        /// <summary>
        /// Creates an incremental provider for options from the global analyzer configuration.
        /// </summary>
        /// <param name="context">The generator initialization context.</param>
        /// <returns>
        /// Options for the current compilation, including one diagnostic per invalid setting
        /// to report during source output.
        /// </returns>
        public static IncrementalValueProvider<GeneratorOptions> CreateProvider(IncrementalGeneratorInitializationContext context) => context.AnalyzerConfigOptionsProvider.Select
        (
            static (provider, _) => FromAnalyzerConfigOptions(provider.GlobalOptions)
        );
    }
}
