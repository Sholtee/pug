/********************************************************************************
* SyntaxLowererBase.cs                                                          *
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

namespace Pug.ASTLowerer
{
    using Compilation;
    using Properties;

    /// <summary>
    /// Provides shared Roslyn construction operations for syntax lowerers.
    /// </summary>
    internal abstract class SyntaxLowererBase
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
        /// Gets the enclosing type of <paramref name="type"/>, preserving constructed generic arguments.
        /// </summary>
        /// <returns>The enclosing type, or <see langword="null"/> when <paramref name="type"/> is not nested.</returns>
        private static Type? GetEnclosingType(Type type)
        {
            Type? enclosingType = type.DeclaringType;

            if (enclosingType is not null && type is { IsGenericParameter: false, IsGenericTypeDefinition: false })
            {
                int genericArgumentCount = enclosingType.GetGenericArguments().Length;

                if (genericArgumentCount > 0)
                {
                    Type[] genericArguments = new Type[genericArgumentCount];
                    Array.Copy(type.GetGenericArguments(), genericArguments, genericArgumentCount);

                    enclosingType = enclosingType.MakeGenericType(genericArguments);
                }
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

        private static TypeSyntax CreateTypeCore(CompilationContext? compilationContext, Type type, IReadOnlyList<TypeSyntax>? typeArguments)
        {
            if (type == typeof(void))
                return PredefinedType
                (
                    Token(SyntaxKind.VoidKeyword)
                );

            if (type.IsArray)
                return ArrayType
                (
                    CreateTypeCore(compilationContext, type.GetElementType()!, null)
                )
                .WithRankSpecifiers
                (
                    SingletonList
                    (
                        ArrayRankSpecifier
                        (
                            SeparatedList<ExpressionSyntax>
                            (
                                Enumerable.Repeat(OmittedArraySizeExpression(), type.GetArrayRank())
                            )
                        )
                    )
                );

            List<NameSyntax> names = [];

            if (type is { IsNested: true, IsGenericParameter: false })
                names.Add
                (
                    (NameSyntax) CreateTypeCore(compilationContext, GetEnclosingType(type)!, null)
                );

            string[] parts = GetDelimitedName(type);

            names.AddRange
            (
                parts.Take(parts.Length - 1).Select(IdentifierName)
            );

            IEnumerable<TypeSyntax> genericArguments = typeArguments is null
                ? GetOwnGenericArguments(type).Select
                (
                    genericArgument => CreateTypeCore(compilationContext, genericArgument, null)
                )
                : typeArguments;

            names.Add
            (
                genericArguments.ToList() is { Count: > 0 } arguments
                    ? GenericName(parts[^1]).WithTypeArgumentList
                    (
                        TypeArgumentList
                        (
                            SeparatedList(arguments)
                        )
                    )
                    : IdentifierName(parts[^1])
            );

            compilationContext?.AddType(type);

            if (type is { IsNested: false, IsGenericParameter: false })
                names[0] = AliasQualifiedName
                (
                    IdentifierName
                    (
                        Token(SyntaxKind.GlobalKeyword)
                    ),
                    (SimpleNameSyntax) names[0]
                );

            return Qualify(names);
        }

        private static ExpressionSyntax CreateLiteralCore(CompilationContext? compilationContext, object? value) => value switch
        {
            null => LiteralExpression(SyntaxKind.NullLiteralExpression),
            int integer => LiteralExpression(SyntaxKind.NumericLiteralExpression, Literal(integer)),
            double number => LiteralExpression(SyntaxKind.NumericLiteralExpression, Literal(number)),
            bool boolean => LiteralExpression(boolean ? SyntaxKind.TrueLiteralExpression : SyntaxKind.FalseLiteralExpression),
            string text => LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(text)),
            Enum enumeration => CastExpression
            (
                CreateTypeCore(compilationContext, enumeration.GetType(), null),
                CreateLiteralCore(compilationContext, Convert.ToInt32(enumeration))
            ),
            _ => throw new ArgumentException(Resources.SyntaxLowererBase_UnsupportedLiteral, nameof(value))
        };

        private static AttributeSyntax CreateAttributeCore(CompilationContext? compilationContext, Type type, IReadOnlyCollection<object?>? arguments, IReadOnlyDictionary<string, ExpressionSyntax>? initializers)
        {
            AttributeSyntax attribute = Attribute
            (
                (NameSyntax) CreateTypeCore(compilationContext, type, null)
            );

            List<AttributeArgumentSyntax> attributeArguments = [];

            if (arguments?.Count > 0)
                attributeArguments.AddRange
                (
                    arguments.Select
                    (
                        argument => AttributeArgument
                        (
                            CreateLiteralCore(compilationContext, argument)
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

            return attributeArguments.Count is 0
                ? attribute
                : attribute.WithArgumentList
                (
                    AttributeArgumentList
                    (
                        SeparatedList(attributeArguments)
                    )
                );
        }
        #endregion

        /// <summary>
        /// Converts a <see cref="Type"/> to Roslyn's <see cref="TypeSyntax"/>.
        /// </summary>
        /// <remarks>
        /// Nested generic types retain their enclosing type, while non-nested types are qualified through either
        /// <c>global::</c> or the alias assigned by the compilation context.
        /// </remarks>
        public static TypeSyntax CreateType(LoweringContext context, Type type) => CreateTypeCore(context.CompilationContext, type, null);

        /// <summary>
        /// Converts a generic <see cref="Type"/> to Roslyn's <see cref="TypeSyntax"/> using the supplied type arguments.
        /// </summary>
        public static TypeSyntax CreateType(LoweringContext context, Type type, params IReadOnlyList<TypeSyntax> typeArguments) =>
            CreateType(context.CompilationContext, type, typeArguments);

        /// <summary>
        /// Converts <paramref name="type"/> to fully qualified Roslyn type syntax and optionally registers it for runtime compilation.
        /// </summary>
        public static TypeSyntax CreateType(CompilationContext? compilationContext, Type type) => CreateTypeCore(compilationContext, type, null);

        /// <summary>
        /// Converts a generic <see cref="Type"/> to fully qualified Roslyn type syntax using the supplied type arguments and optionally registers it for runtime compilation.
        /// </summary>
        public static TypeSyntax CreateType(CompilationContext? compilationContext, Type type, params IReadOnlyList<TypeSyntax> typeArguments) =>
            CreateTypeCore(compilationContext, type, typeArguments);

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
        /// Converts an object representing a supported constant to a C# literal expression.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="value"/> is not a supported literal value.</exception>
        public static ExpressionSyntax CreateLiteral(LoweringContext context, object? value) => CreateLiteralCore(context.CompilationContext, value);

        /// <summary>
        /// Creates an attribute with named initializers and constructor arguments converted to literals.
        /// </summary>
        public static AttributeSyntax CreateAttribute(LoweringContext context, Type type, IReadOnlyCollection<object?>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null) =>
            CreateAttributeCore(context.CompilationContext, type, arguments, initializers);

        /// <summary>
        /// Creates an attribute with named initializers and constructor arguments converted to literals, optionally registering its types for runtime compilation.
        /// </summary>
        public static AttributeSyntax CreateAttribute(CompilationContext? compilationContext, Type type, IReadOnlyCollection<object?>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null) =>
            CreateAttributeCore(compilationContext, type, arguments, initializers);

        /// <summary>
        /// Creates an object with the supplied constructor arguments and initializer.
        /// </summary>
        public static ObjectCreationExpressionSyntax CreateObject(LoweringContext context, Type type, IReadOnlyCollection<ExpressionSyntax>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null)
        {
            ObjectCreationExpressionSyntax objectCreation = ObjectCreationExpression
            (
                CreateType(context, type)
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
