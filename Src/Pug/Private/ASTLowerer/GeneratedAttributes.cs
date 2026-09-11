/********************************************************************************
* GeneratedAttributes.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using Compilation;

    /// <summary>
    /// Creates metadata shared by generated declarations.
    /// </summary>
    internal sealed class GeneratedAttributes : SyntaxFactoryBase
    {
        #region Private
        private static readonly string s_generatorVersion = typeof(GeneratedAttributes).Assembly.GetName().Version!.ToString();

        [ExcludeFromCodeCoverage]
        private GeneratedAttributes()
        {
        }

        private static AttributeListSyntax CreateAttributeList(CompilationContext? compilationContext, Type attributeType, params object?[] arguments) => AttributeList
        (
            SingletonSeparatedList
            (
                CreateAttribute(compilationContext, attributeType, arguments)
            )
        );
        #endregion

        /// <summary>
        /// Creates generated-code and coverage metadata, optionally including template provenance.
        /// </summary>
        public static SyntaxList<AttributeListSyntax> Create(CompilationContext? compilationContext, string? templatePath = null)
        {
            List<AttributeListSyntax> result =
            [
                CreateAttributeList(compilationContext, typeof(GeneratedCodeAttribute), "Pug", s_generatorVersion),
                CreateAttributeList(compilationContext, typeof(ExcludeFromCodeCoverageAttribute))
            ];

            if (templatePath is not null)
                result.Add(CreateAttributeList(compilationContext, typeof(TemplateSourceAttribute), templatePath));

            return List(result);
        }
    }
}
