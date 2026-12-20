/********************************************************************************
* CSharpParseOptionsExtensions.cs                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.CodeAnalysis
{
    /// <summary>
    /// Provides <see cref="CSharpParseOptions"/> extensions for parsing embedded and generated C#.
    /// </summary>
    internal static class CSharpParseOptionsExtensions
    {
        private static readonly CSharpParseOptions
            s_latest = new(LanguageVersion.Latest),
            s_minimum = new(LanguageVersion.CSharp8);

        extension(CSharpParseOptions)
        {
            /// <summary>
            /// Gets the shared parsing options for the latest supported C# language version.
            /// </summary>
            public static CSharpParseOptions Latest => s_latest;

            /// <summary>
            /// Gets the minimum parsing options supported by generated renderers, which use C# 8.0 using declarations.
            /// </summary>
            public static CSharpParseOptions Minimum => s_minimum;
        }
    }
}
