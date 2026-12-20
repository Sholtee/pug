/********************************************************************************
* SourceTypes.cs                                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.ASTLowerer.Tests
{
    using Compilation;

    internal static class SourceTypes
    {
        #region Private
        private static readonly CSharpCompilation s_compilation = CSharpCompilation.Create
        (
            "Pug.ASTLowerer.Tests.SourceTypes",
            [
                CSharpSyntaxTree.ParseText
                (
                    """
                    namespace Pug.Tests
                    {
                        public sealed class Data;

                        public sealed class PageData
                        {
                            public static string Static { get; }

                            public string Title { get; }

                            public string WriteOnly { set { } }

                            public string this[int index] => string.Empty;
                        }
                    }
                    """
                )
            ],
            new DependencyCollector(new AssemblyReferenceProvider()).MetadataReferences
        );

        private static INamedTypeSymbol Get(string name) => s_compilation.GetTypeByMetadataName($"Pug.Tests.{name}")!;
        #endregion

        public static INamedTypeSymbol Data { get; } = Get(nameof(Data));

        public static INamedTypeSymbol PageData { get; } = Get(nameof(PageData));
    }
}
