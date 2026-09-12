/********************************************************************************
* CodeGenerationOptionsExtensions.cs                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.Diagnostics;

namespace Pug.SourceGeneration
{
    /// <summary>
    /// Creates code-generation options from source-generator inputs.
    /// </summary>
    internal static class CodeGenerationOptionsExtensions
    {
        extension(CodeGenerationOptions)
        {
            /// <summary>
            /// Creates options from the global analyzer configuration populated by MSBuild
            /// <c>CompilerVisibleProperty</c> items.
            /// </summary>
            public static CodeGenerationOptions FromAnalyzerConfigOptions(AnalyzerConfigOptions options)
            {
                return new CodeGenerationOptions
                {
                    InternalVariableNamePrefix = GetString
                    (
                        "PugInternalVariableNamePrefix",
                        CodeGenerationOptions.DefaultInternalVariableNamePrefix
                    )
                };

                string GetString(string propertyName, string defaultValue) =>
                    options.TryGetValue($"build_property.{propertyName}", out string? value) && value?.Length > 0
                        ? value
                        : defaultValue;
            }
        }
    }
}
