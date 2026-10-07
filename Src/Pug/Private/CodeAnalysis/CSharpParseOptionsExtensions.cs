/********************************************************************************
* CSharpParseOptionsExtensions.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.CodeAnalysis
{
    internal static class CSharpParseOptionsExtensions
    {
        private static readonly CSharpParseOptions s_latest = new(LanguageVersion.Latest);

        extension(CSharpParseOptions)
        {
            /// <summary>
            /// Gets the shared parsing options for the latest supported C# language version.
            /// </summary>
            public static CSharpParseOptions Latest => s_latest;
        }
    }
}
