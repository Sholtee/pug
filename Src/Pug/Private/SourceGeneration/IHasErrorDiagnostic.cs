/********************************************************************************
* IHasErrorDiagnostic.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;

namespace Pug.SourceGeneration
{
    internal interface IHasErrorDiagnostic
    {
        bool IsValid { get; }

        Diagnostic? ErrorDiagnostic { get; }
    }
}
