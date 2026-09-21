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
    using CodeAnalysis;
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

        private static AttributeListSyntax CreateAttributeList(DependencyCollector? dependencyCollector, Type attributeType, params object?[] arguments) => AttributeList
        (
            SingletonSeparatedList
            (
                CreateAttribute(dependencyCollector, attributeType, arguments)
            )
        );
        #endregion

        /// <summary>
        /// Creates generated-code and coverage metadata, optionally including template provenance.
        /// </summary>
        public static SyntaxList<AttributeListSyntax> Create(DependencyCollector? dependencyCollector, string? templatePath = null)
        {
            List<AttributeListSyntax> result =
            [
                CreateAttributeList(dependencyCollector, typeof(GeneratedCodeAttribute), "Pug", s_generatorVersion),
                CreateAttributeList(dependencyCollector, typeof(ExcludeFromCodeCoverageAttribute))
            ];

            if (templatePath is not null)
                result.Add(CreateAttributeList(dependencyCollector, typeof(TemplateSourceAttribute), templatePath));

            return List(result);
        }
    }
}
