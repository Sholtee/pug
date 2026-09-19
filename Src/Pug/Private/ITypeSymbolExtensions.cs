/********************************************************************************
* ITypeSymbolExtensions.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

namespace Pug
{
    internal static class ITypeSymbolExtensions
    {
        extension(ITypeSymbol type)
        {
            public IEnumerable<INamedTypeSymbol> GetTypes()
            {
                if (type is not INamedTypeSymbol namedType)
                    yield break;

                for (INamedTypeSymbol? t = namedType; t is not null; t = t.BaseType)
                    yield return t;

                if (namedType.TypeKind is TypeKind.Interface)
                    foreach (INamedTypeSymbol @interface in namedType.AllInterfaces)
                        yield return @interface;
            }

            /// <summary>
            /// Enumerates the public readable instance properties exposed to source-generated templates.
            /// </summary>
            /// <remarks>
            /// Properties on the data type take precedence over base-type and inherited-interface
            /// properties with the same name. Indexers and properties without a public getter are excluded.
            /// </remarks>
            public IEnumerable<IPropertySymbol> GetProperties()
            {
                HashSet<string> properties = new(StringComparer.Ordinal);

                foreach (INamedTypeSymbol t in type.GetTypes())
                    foreach (IPropertySymbol property in t.GetMembers().OfType<IPropertySymbol>())
                        if (property is { DeclaredAccessibility: Accessibility.Public, IsIndexer: false, IsStatic: false, GetMethod.DeclaredAccessibility: Accessibility.Public } && properties.Add(property.Name))
                            yield return property;
            }

            public bool IsPublicType => type switch
            {
                IArrayTypeSymbol array => array.ElementType.IsPublicType,
                INamedTypeSymbol named => named is
                {
                    TypeKind: not TypeKind.Error,
                    SpecialType: not SpecialType.System_Void,
                    IsUnboundGenericType: false,
                    IsRefLikeType: false,
                    IsStatic: false,
                    DeclaredAccessibility: Accessibility.Public
                } &&
                    (named.ContainingType is null || named.ContainingType.IsPublicType) &&
                    named.TypeArguments.All(get_IsPublicType),
                _ => false
            };
        }
    }
}
