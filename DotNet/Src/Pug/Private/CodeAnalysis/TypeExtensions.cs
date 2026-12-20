/********************************************************************************
* TypeExtensions.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

namespace Pug.CodeAnalysis
{
    /// <summary>
    /// Provides <see cref="Type"/> extensions for inspecting runtime types during C# generation.
    /// </summary>
    internal static class TypeExtensions
    {
        extension(Type type)
        {
            /// <summary>
            /// Visits the model and its ancestors in derived-first order, as in source generation.
            /// Classes expose their base types and interfaces expose their inherited interfaces.
            /// </summary>
            public IEnumerable<Type> GetModelTypes()
            {
                if (!type.IsInterface)
                {
                    for (Type? current = type; current is not null; current = current.BaseType)
                        yield return current;

                    yield break;
                }

                // GetInterfaces can list a shared base before another interface that hides its
                // property. Reverse postorder puts each interface before its bases, as in Roslyn.
                Stack<Type> interfaces = new();
                VisitInterface(type, [], interfaces);

                foreach (Type ancestor in interfaces)
                    yield return ancestor;

                static void VisitInterface(Type current, HashSet<Type> visited, Stack<Type> order)
                {
                    if (!visited.Add(current))
                        return;

                    Type[] inherited = current.GetInterfaces();
                    for (int i = inherited.Length - 1; i >= 0; i--)
                        VisitInterface(inherited[i], visited, order);

                    order.Push(current);
                }
            }

            /// <summary>
            /// Gets the namespace and type-name components without generic arity markers.
            /// For nested types the enclosing type supplies the qualification separately.
            /// </summary>
            public string[] GetDelimitedName()
            {
                Type definition = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
                string name = definition.IsNested ? definition.Name : definition.ToString();
                int genericSuffix = name.IndexOf('`');

                if (genericSuffix >= 0)
                    name = name[..genericSuffix];

                return name.Split(Type.Delimiter);
            }

            /// <summary>
            /// Gets the enclosing type of a nested type, preserving constructed generic arguments.
            /// </summary>
            public Type GetEnclosingType()
            {
                Type enclosingType = type.DeclaringType;

                if (!type.IsGenericTypeDefinition)
                {
                    int genericArgumentCount = enclosingType.GetGenericArguments().Length;

                    if (genericArgumentCount > 0)
                        enclosingType = enclosingType.MakeGenericType
                        (
                            type.GetGenericArguments().AsSpan()[..genericArgumentCount].ToArray()
                        );
                }

                return enclosingType;
            }

            /// <summary>
            /// Gets the generic arguments declared directly by this type, excluding enclosing types' arguments.
            /// </summary>
            public IEnumerable<Type> GetOwnGenericArguments()
            {
                if (!type.IsGenericType)
                    return [];

                return type
                    .GetGenericArguments()
                    .Skip(type.DeclaringType?.GetGenericArguments().Length ?? 0);
            }
        }
    }
}
