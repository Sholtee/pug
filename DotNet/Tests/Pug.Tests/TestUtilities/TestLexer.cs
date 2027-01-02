/********************************************************************************
* TestLexer.cs                                                                  *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.TestUtilities
{
    using CodeAnalysis;
    using Lexer;

    /// <summary>
    /// Supplies a reusable lexer for tests that use the default C# language options.
    /// </summary>
    internal static class TestLexer
    {
        public static Lexer Default { get; } = new(CSharpParseOptions.Latest);

        public static UsingToken Import(string name) => new()
        {
            Value = new
            (
                SyntaxFactory.ParseName(name),
                null
            ),
            NormalizedName = name,
            SourceSpan = default
        };
    }
}
