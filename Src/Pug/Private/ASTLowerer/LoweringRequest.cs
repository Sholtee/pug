/********************************************************************************
* LoweringRequest.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.ASTLowerer
{
    using Compilation;

    /// <summary>
    /// Contains immutable caller-supplied inputs for one lowering operation.
    /// </summary>
    internal sealed record LoweringRequest(TypeSyntax DataType)
    {
        /// <summary>
        /// Creates a request for a reflection-backed data type and optionally registers it for runtime compilation.
        /// </summary>
        public LoweringRequest(Type dataType, CompilationContext? compilationContext = null) : this(SyntaxLowererBase.CreateType(compilationContext, dataType))
        {
        }
    }
}
