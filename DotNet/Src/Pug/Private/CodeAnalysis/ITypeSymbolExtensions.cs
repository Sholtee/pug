/********************************************************************************
* ITypeSymbolExtensions.cs                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

namespace Pug.CodeAnalysis
{
    /// <summary>
    /// Extends <see cref="ITypeSymbol"/> to inspect model types and their members during source generation.
    /// </summary>
    internal static class ITypeSymbolExtensions
    {
        private static readonly SymbolDisplayFormat s_fullyQualifiedFormat = SymbolDisplayFormat
            .FullyQualifiedFormat
            .RemoveMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.UseSpecialTypes)
            .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.ExpandNullable);

        extension(ITypeSymbol type)
        {
            /// <summary>
            /// Formats model and property types for generated code and template fingerprints.
            /// </summary>
            /// <returns>A fully qualified name with the same spelling for predefined and nullable value types as runtime compilation.</returns>
            public string ToFullyQualifiedName() => type.ToDisplayString(s_fullyQualifiedFormat);

            /// <summary>
            /// Enumerates named types from most derived to least derived.
            /// </summary>
            /// <remarks>
            /// Array hierarchies start at <see cref="Array"/>. For an interface, inherited interfaces
            /// follow the interface itself and each ancestor is returned once.
            /// </remarks>
            /// <returns>The named type hierarchy.</returns>
            public IEnumerable<INamedTypeSymbol> GetTypes()
            {
                for (INamedTypeSymbol? t = type as INamedTypeSymbol ?? type.BaseType; t is not null; t = t.BaseType)
                    yield return t;

                if (type.TypeKind is TypeKind.Interface)
                    foreach (INamedTypeSymbol @interface in type.AllInterfaces)
                        yield return @interface;
            }

            /// <summary>
            /// Enumerates the public readable instance properties exposed to source-generated templates.
            /// </summary>
            /// <remarks>
            /// Properties on the data type take precedence over base-type and inherited-interface
            /// properties with the same name. Indexers and properties without a public getter are excluded.
            /// </remarks>
            /// <returns>The eligible properties, ordered from the most-derived declaration to its ancestors.</returns>
            public IEnumerable<IPropertySymbol> GetProperties()
            {
                HashSet<string> properties = new(StringComparer.Ordinal);

                foreach (INamedTypeSymbol t in type.GetTypes())
                    foreach (IPropertySymbol property in t.GetMembers().OfType<IPropertySymbol>())
                        if (property is { DeclaredAccessibility: Accessibility.Public, IsIndexer: false, IsStatic: false, GetMethod.DeclaredAccessibility: Accessibility.Public } && properties.Add(property.Name))
                            yield return property;
            }

            /// <summary>
            /// Gets the receiver cast needed to bind an inherited property to its declaring type.
            /// A derived member can hide the selected getter, and inherited interfaces can share a name.
            /// </summary>
            public string? GetPropertyReceiverTypeName(IPropertySymbol property) =>
                SymbolEqualityComparer.Default.Equals(type, property.ContainingType) ? null : property.ContainingType.ToFullyQualifiedName();

            /// <summary>
            /// Gets whether the type can be referenced through the public source-generation surface.
            /// </summary>
            /// <remarks>
            /// Arrays are eligible when their element type is eligible. Named types must be public, bound,
            /// non-static, non-ref-like, non-void types whose containing types and type arguments are also eligible.
            /// </remarks>
            /// <value><see langword="true"/> when the type is eligible; otherwise, <see langword="false"/>.</value>
            public bool IsPublicType => type switch
            {
                IArrayTypeSymbol array => array.ElementType.IsPublicType,
                INamedTypeSymbol named =>
                    named is
                    {
                        TypeKind: not TypeKind.Error,
                        SpecialType: not SpecialType.System_Void,
                        IsUnboundGenericType: false,
                        IsRefLikeType: false,
                        IsStatic: false,
                        DeclaredAccessibility: Accessibility.Public,
                        ContainingType: null or { IsPublicType: true }
                    } &&
                    named.TypeArguments.All(get_IsPublicType),
                _ => false
            };
        }
    }
}
