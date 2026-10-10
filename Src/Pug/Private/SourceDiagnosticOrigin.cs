/********************************************************************************
* SourceDiagnosticOrigin.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug
{
    /// <summary>
    /// Identifies the pipeline stage that produced a source diagnostic.
    /// </summary>
    internal enum SourceDiagnosticOrigin : byte
    {
        /// <summary>The diagnostic was created without an explicit origin.</summary>
        Unknown = 0,

        /// <summary>Tokenization, including embedded C# syntax validation.</summary>
        Lexer,

        /// <summary>Source resolution, inclusion, or template inheritance.</summary>
        Composition,

        /// <summary>Parsing composed tokens into the template AST.</summary>
        Parser,

        /// <summary>Lowering the template AST into C#.</summary>
        Lowering,

        /// <summary>C# compilation diagnostics mapped back to template source.</summary>
        Compilation
    }
}
