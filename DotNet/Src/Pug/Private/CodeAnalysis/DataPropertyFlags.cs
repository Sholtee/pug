/********************************************************************************
* DataPropertyFlags.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Linq;
using System.Reflection;

using Microsoft.CodeAnalysis;

namespace Pug.CodeAnalysis
{
    /// <summary>
    /// Describes model property characteristics that are absent from C# type syntax.
    /// </summary>
    [Flags]
    internal enum DataPropertyFlags : byte
    {
        None = 0,
        ByRefOrRefLike = 1 << 0
    }

    /// <summary>
    /// Extends <see cref="DataPropertyFlags"/> to classify model properties from Roslyn symbols and reflection metadata.
    /// </summary>
    internal static class DataPropertyFlagsExtensions
    {
        extension(DataPropertyFlags)
        {
            /// <summary>
            /// Gets the flags used by source generation and its cache key.
            /// </summary>
            public static DataPropertyFlags For(IPropertySymbol property) =>
                property.RefKind is not RefKind.None || property.Type.IsRefLikeType
                    ? DataPropertyFlags.ByRefOrRefLike
                    : DataPropertyFlags.None;

            /// <summary>
            /// Gets the flags used when compiling a template at runtime.
            /// </summary>
            public static DataPropertyFlags For(PropertyInfo property)
            {
                Type propertyType = property.PropertyType;

                // .NET Standard 2.0 lacks Type.IsByRefLike, so check the marker by name.
                bool refLike = propertyType is { IsValueType: true, IsPrimitive: false } && propertyType.CustomAttributes.Any
                (
                    static attribute => attribute.AttributeType.FullName is "System.Runtime.CompilerServices.IsByRefLikeAttribute"
                );
                return propertyType.IsByRef || refLike ? DataPropertyFlags.ByRefOrRefLike : DataPropertyFlags.None;
            }
        }
    }
}
