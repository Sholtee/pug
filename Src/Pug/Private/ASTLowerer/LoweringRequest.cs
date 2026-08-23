/********************************************************************************
* LoweringRequest.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.ASTLowerer
{
    /// <summary>
    /// Contains immutable caller-supplied inputs for one lowering operation.
    /// </summary>
    internal sealed record LoweringRequest(TypeSyntax DataType);
}
