/********************************************************************************
* CodeGenerationOptionsExtensions.cs                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.ASTLowerer
{
    /// <summary>
    /// Provides internal name construction for code-generation options.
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
