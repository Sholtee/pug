/********************************************************************************
* AccessCheckAttributes.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.Compilation
{
    using CodeAnalysis;

    using static CodeAnalysis.SyntaxFactoryHelpers;

    /// <summary>
    /// Emits the runtime access grants for a compilation that bypasses accessibility checks.
    /// </summary>
    internal static class AccessCheckAttributes
    {
        #region Private
        // Keep the declaration independent of the caller's selected C# language version.
        private static readonly CompilationUnitSyntax s_declaration = ParseCompilationUnit
        (
            """
            namespace System.Runtime.CompilerServices
            {
                [global::System.AttributeUsage(global::System.AttributeTargets.Assembly, AllowMultiple = true)]
                internal sealed class IgnoresAccessChecksToAttribute : global::System.Attribute
                {
                    public IgnoresAccessChecksToAttribute(string assemblyName)
                    {
                        AssemblyName = assemblyName;
                    }

                    public string AssemblyName { get; }
                }
            }
            """,
            options: CSharpParseOptions.Minimum
        );

        private static readonly NameSyntax s_attributeName = CreateAttributeName();

        private static NameSyntax CreateAttributeName()
        {
            NamespaceDeclarationSyntax attributeNamespace = (NamespaceDeclarationSyntax) s_declaration
                .Members
                .Single();

            IdentifierNameSyntax root = attributeNamespace
                .Name
                .DescendantNodesAndSelf()
                .OfType<IdentifierNameSyntax>()
                .First();

            return Qualify
            (
                attributeNamespace.Name.ReplaceNode
                (
                    root,
                    AliasQualifiedName
                    (
                        IdentifierName
                        (
                            Token(SyntaxKind.GlobalKeyword)
                        ),
                        root
                    )
                ),
                IdentifierName
                (
                    ((ClassDeclarationSyntax) attributeNamespace.Members.Single()).Identifier
                )
            );
        }
        #endregion

        /// <summary>
        /// Adds an internal attribute definition and one assembly-level grant per selected reference in a single syntax tree.
        /// </summary>
        public static CSharpCompilation AddTo(CSharpCompilation compilation, IEnumerable<string> assemblyNames, CSharpParseOptions parseOptions)
        {
            CompilationUnitSyntax unit = s_declaration.WithAttributeLists
            (
                SingletonList
                (
                    AttributeList
                    (
                        AttributeTargetSpecifier
                        (
                            Token(SyntaxKind.AssemblyKeyword)
                        ),
                        SeparatedList
                        (
                            assemblyNames.Select
                            (
                                assemblyName => CreateAttribute(null, s_attributeName, [assemblyName])
                            )
                        )
                    )
                )
            );

            return compilation.AddSyntaxTrees
            (
                CSharpSyntaxTree.Create(unit, parseOptions, path: "Pug.AccessChecks.g.cs")
            );
        }
    }
}
