/********************************************************************************
* SyntaxFactoryHelpers.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.CodeAnalysis
{
    using Compilation;

    /// <summary>
    /// Provides shared Roslyn operations for constructing C# syntax and checking identifiers.
    /// </summary>
    internal static class SyntaxFactoryHelpers
    {
        #region Private
        /// <summary>
        /// Gets the namespace and type-name components of <paramref name="type"/> without generic arity markers.
        /// </summary>
        /// <returns>The delimited name components, with the type name as the final item.</returns>
        private static string[] GetDelimitedName(Type type)
        {
            if (type.IsGenericType)
                type = type.GetGenericTypeDefinition();

            string name = type.IsNested ? type.Name : type.ToString();
            int genericSuffix = name.IndexOf('`');

            if (genericSuffix >= 0)
                name = name[..genericSuffix];

            return name.Split(Type.Delimiter);
        }

        /// <summary>
        /// Gets the enclosing type of the nested <paramref name="type"/>, preserving constructed generic arguments.
        /// </summary>
        /// <returns>The enclosing type.</returns>
        private static Type GetEnclosingType(Type type)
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
        /// Gets only the generic arguments declared directly by <paramref name="type"/>.
        /// </summary>
        /// <returns>The generic arguments excluding arguments inherited from enclosing types.</returns>
        private static IEnumerable<Type> GetOwnGenericArguments(Type type)
        {
            if (!type.IsGenericType)
                return [];

            return type.GetGenericArguments().Skip(type.DeclaringType?.GetGenericArguments().Length ?? 0);
        }

        private static TypeSyntax CreateTypeCore(DependencyCollector? dependencyCollector, Type type, IReadOnlyList<TypeSyntax>? typeArguments)
        {
            if (type == typeof(void))
                return PredefinedType
                (
                    Token(SyntaxKind.VoidKeyword)
                );

            if (type.IsArray)
            {
                TypeSyntax element = CreateTypeCore
                (
                    dependencyCollector,
                    type.GetElementType(),
                    null
                );

                ArrayRankSpecifierSyntax rank = ArrayRankSpecifier
                (
                    SeparatedList<ExpressionSyntax>
                    (
                        Enumerable.Repeat(OmittedArraySizeExpression(), type.GetArrayRank())
                    )
                );

                // C# places the outermost rank first, e.g. object[][,] is a vector of matrices.
                return element is ArrayTypeSyntax array
                    ? array.WithRankSpecifiers
                    (
                        array.RankSpecifiers.Insert(0, rank)
                    )
                    : ArrayType
                    (
                        element,
                        SingletonList(rank)
                    );
            }

            List<NameSyntax> names = [];

            if (type is { IsNested: true, IsGenericParameter: false })
                names.Add
                (
                    (NameSyntax) CreateTypeCore(dependencyCollector, GetEnclosingType(type), null)
                );

            string[] parts = GetDelimitedName(type);

            names.AddRange
            (
                parts.Take(parts.Length - 1).Select(IdentifierName)
            );

            IEnumerable<TypeSyntax> genericArguments = typeArguments ?? GetOwnGenericArguments(type).Select
            (
                genericArgument => CreateTypeCore(dependencyCollector, genericArgument, null)
            );

            names.Add
            (
                genericArguments.ToList() is not { Count: > 0 } arguments ? IdentifierName(parts[^1]) : GenericName(parts[^1]).WithTypeArgumentList
                (
                    TypeArgumentList
                    (
                        SeparatedList(arguments)
                    )
                )
            );

            if (type is { IsNested: false, IsGenericParameter: false })
                names[0] = AliasQualifiedName
                (
                    IdentifierName
                    (
                        Token(SyntaxKind.GlobalKeyword)
                    ),
                    (SimpleNameSyntax) names[0]
                );

            dependencyCollector?.AddType(type);

            return Qualify(names);
        }

        private static ExpressionSyntax CreateLiteralCore(DependencyCollector? dependencyCollector, LiteralValue value) => value switch
        {
            null => LiteralExpression(SyntaxKind.NullLiteralExpression),
            int integer => LiteralExpression
            (
                SyntaxKind.NumericLiteralExpression,
                Literal(integer)
            ),
            double number => LiteralExpression
            (
                SyntaxKind.NumericLiteralExpression,
                Literal(number)
            ),
            bool boolean => LiteralExpression
            (
                boolean ? SyntaxKind.TrueLiteralExpression : SyntaxKind.FalseLiteralExpression
            ),
            string text => LiteralExpression
            (
                SyntaxKind.StringLiteralExpression,
                Literal(text)
            ),
            Enum enumeration => CastExpression
            (
                CreateTypeCore
                (
                    dependencyCollector,
                    enumeration.GetType(),
                    null
                ),
                CreateLiteralCore
                (
                    dependencyCollector,
                    Convert.ToInt32(enumeration)
                )
            )
        };

        private static AttributeSyntax CreateAttributeCore(DependencyCollector? dependencyCollector, NameSyntax name, IReadOnlyCollection<LiteralValue>? arguments, IReadOnlyDictionary<string, ExpressionSyntax>? initializers)
        {
            AttributeSyntax attribute = Attribute(name);

            List<AttributeArgumentSyntax> attributeArguments = [];

            if (arguments?.Count > 0)
                attributeArguments.AddRange
                (
                    arguments.Select
                    (
                        argument => AttributeArgument
                        (
                            CreateLiteralCore(dependencyCollector, argument)
                        )
                    )
                );

            if (initializers?.Count > 0)
                attributeArguments.AddRange
                (
                    initializers.Select
                    (
                        static initializer => AttributeArgument(initializer.Value).WithNameEquals
                        (
                            NameEquals
                            (
                                IdentifierName(initializer.Key)
                            )
                        )
                    )
                );

            return attributeArguments.Count is 0 ? attribute : attribute.WithArgumentList
            (
                AttributeArgumentList
                (
                    SeparatedList(attributeArguments)
                )
            );
        }
        #endregion

        /// <summary>
        /// Converts <paramref name="type"/> to fully qualified Roslyn type syntax and optionally registers it for runtime compilation.
        /// </summary>
        public static TypeSyntax CreateType(DependencyCollector? dependencyCollector, Type type) =>
            CreateTypeCore(dependencyCollector, type, null);

        /// <summary>
        /// Converts a generic <see cref="Type"/> to fully qualified Roslyn type syntax using the supplied type arguments and optionally registers it for runtime compilation.
        /// </summary>
        public static TypeSyntax CreateType(DependencyCollector? dependencyCollector, Type type, params IReadOnlyList<TypeSyntax> typeArguments) =>
            CreateTypeCore(dependencyCollector, type, typeArguments);

        /// <summary>
        /// Qualifies a sequence of names from left to right.
        /// </summary>
        public static NameSyntax Qualify(params IReadOnlyList<NameSyntax> names)
        {
            return Qualify(names, names.Count - 1);

            static NameSyntax Qualify(IReadOnlyList<NameSyntax> names, int currentIndex)
            {
                NameSyntax last = names[currentIndex];
                if (currentIndex is 0)
                    return last;

                return QualifiedName
                (
                    Qualify(names, currentIndex - 1),
                    (SimpleNameSyntax) last
                );
            }
        }

        /// <summary>
        /// Checks whether <paramref name="text"/> is a C# identifier whose value matches its spelling.
        /// </summary>
        public static bool IsUnescapedIdentifier(string text)
        {
            // Roslyn strips verbatim prefixes and formatting characters from an identifier's value.
            SyntaxToken token = ParseToken(text);
            return token.IsKind(SyntaxKind.IdentifierToken) && token.ValueText == text;
        }

        /// <summary>
        /// Converts a supported constant to a C# literal expression.
        /// </summary>
        public static ExpressionSyntax CreateLiteral(DependencyCollector? dependencyCollector, LiteralValue value) => CreateLiteralCore(dependencyCollector, value);

        /// <summary>
        /// Creates a typed array initializer or an <c>Array.Empty&lt;T&gt;()</c> call for empty input.
        /// </summary>
        public static ExpressionSyntax CreateArray(DependencyCollector? dependencyCollector, Type elementType, IEnumerable<ExpressionSyntax> elements)
        {
            TypeSyntax type = CreateType(dependencyCollector, elementType);

            return SeparatedList(elements) is { Count: > 0 } expressions
                ? ArrayCreationExpression
                (
                    ArrayType
                    (
                        type,
                        SingletonList
                        (
                            ArrayRankSpecifier
                            (
                                SingletonSeparatedList<ExpressionSyntax>
                                (
                                    OmittedArraySizeExpression()
                                )
                            )
                        )
                    ),
                    InitializerExpression(SyntaxKind.ArrayInitializerExpression, expressions)
                )
                : InvocationExpression
                (
                    CreateType(dependencyCollector, typeof(Array)).AccessMember
                    (
                        GenericName
                        (
                            Identifier(nameof(Array.Empty)),
                            TypeArgumentList
                            (
                                SingletonSeparatedList(type)
                            )
                        )
                    )
                );
        }

        /// <summary>
        /// Creates an attribute with named initializers and constructor arguments converted to literals, optionally registering its types for runtime compilation.
        /// </summary>
        public static AttributeSyntax CreateAttribute(DependencyCollector? dependencyCollector, Type type, IReadOnlyCollection<LiteralValue>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null) => CreateAttribute
        (
            dependencyCollector,
            (NameSyntax) CreateTypeCore(dependencyCollector, type, null),
            arguments,
            initializers
        );

        /// <summary>
        /// Creates an attribute with a caller-supplied name.
        /// </summary>
        public static AttributeSyntax CreateAttribute(DependencyCollector? dependencyCollector, NameSyntax name, IReadOnlyCollection<LiteralValue>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null) =>
            CreateAttributeCore(dependencyCollector, name, arguments, initializers);

        /// <summary>
        /// Creates an object with the supplied constructor arguments and initializer, optionally registering its type for runtime compilation.
        /// </summary>
        public static ObjectCreationExpressionSyntax CreateObject(DependencyCollector? dependencyCollector, Type type, IReadOnlyCollection<ExpressionSyntax>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null)
        {
            ObjectCreationExpressionSyntax objectCreation = ObjectCreationExpression
            (
                CreateType(dependencyCollector, type)
            );

            if (arguments?.Count > 0)
                objectCreation = objectCreation.WithArgumentList
                (
                    ArgumentList
                    (
                        SeparatedList
                        (
                            arguments.Select(Argument)
                        )
                    )
                );

            if (initializers?.Count > 0)
                objectCreation = objectCreation.WithInitializer
                (
                    InitializerExpression
                    (
                        SyntaxKind.ObjectInitializerExpression,
                        SeparatedList<ExpressionSyntax>
                        (
                            initializers.Select
                            (
                                static initializer => AssignmentExpression
                                (
                                    SyntaxKind.SimpleAssignmentExpression,
                                    IdentifierName(initializer.Key),
                                    initializer.Value
                                )
                            )
                        )
                    )
                );

            return objectCreation;
        }
    }
}
