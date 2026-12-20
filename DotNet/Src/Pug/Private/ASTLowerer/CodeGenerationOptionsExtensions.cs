/********************************************************************************
* CodeGenerationOptionsExtensions.cs                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.ASTLowerer
{
    /// <summary>
    /// Provides helpers for applying <see cref="CodeGenerationOptions"/> when lowering templates to C#.
    /// </summary>
    internal static class CodeGenerationOptionsExtensions
    {
        /// <summary>
        /// Creates an internal variable name from the configured prefix and <paramref name="name"/>.
        /// </summary>
        public static string CreateInternalVariableName(this CodeGenerationOptions options, string name) =>
            string.Concat(options.InternalVariableNamePrefix, name);
    }
}
