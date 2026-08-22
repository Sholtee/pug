/********************************************************************************
* SyntaxFactoryBase.cs                                                          *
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
    /// Represents the base class of syntax factories.
    /// </summary>
    internal abstract class SyntaxFactoryBase(CompilationContext compilationContext)
    {
        #region Private
        /// <summary>
        /// Gets the namespace and type-name components of <paramref name="type"/> without generic arity markers.
        /// </summary>
        /// <returns>The delimited name components, with the type name as the final item.</returns>
        private static IReadOnlyList<string> GetDelimitedName(Type type)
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
        #endregion

        /// <summary>
        /// Converts a <see cref="Type"/> to Roslyn's <see cref="TypeSyntax"/>.
        /// </summary>
        /// <remarks>
        /// Nested generic types retain their enclosing type, while non-nested types are qualified through either
        /// <c>global::</c> or the alias assigned by the compilation context.
        /// </remarks>
#if DEBUG
        internal
#endif
        protected TypeSyntax ConvertToTypeSyntax(Type type)
        {
            if (type == typeof(void))
                return PredefinedType
                (
                    Token(SyntaxKind.VoidKeyword)
                );

            if (type.IsArray)
                return ArrayType
                (
                    ConvertToTypeSyntax(type.GetElementType()!)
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
                    (NameSyntax) ConvertToTypeSyntax(GetEnclosingType(type)!)
                );

            IReadOnlyList<string> parts = GetDelimitedName(type);

            names.AddRange
            (
                parts.Take(parts.Count - 1).Select(IdentifierName)
            );

            names.Add
            (
                GetOwnGenericArguments(type)
                    .Select
                    (
                        ConvertToTypeSyntax
                    )
                    .ToList() is { Count: > 0 } genericArguments
                        ? GenericName(parts[^1]).WithTypeArgumentList
                        (
                            TypeArgumentList
                            (
                                SeparatedList(genericArguments)
                            )
                        )
                        : IdentifierName(parts[^1])
            );

            CompilationContext.AddType(type);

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

        /// <summary>
        /// Converts <typeparamref name="T"/> to Roslyn's <see cref="TypeSyntax"/>.
        /// </summary>
#if DEBUG
        internal
#endif
        protected TypeSyntax ConvertToTypeSyntax<T>() => ConvertToTypeSyntax(typeof(T));

        /// <summary>
        /// Qualifies a sequence of names from left to right.
        /// </summary>
#if DEBUG
        internal
#endif
        protected static NameSyntax Qualify(params IReadOnlyList<NameSyntax> names)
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
#if DEBUG
        internal
#endif
        protected ExpressionSyntax ConvertToLiteralExpression(object? value) => value switch
        {
            null => LiteralExpression(SyntaxKind.NullLiteralExpression),
            int integer => LiteralExpression(SyntaxKind.NumericLiteralExpression, Literal(integer)),
            double number => LiteralExpression(SyntaxKind.NumericLiteralExpression, Literal(number)),
            bool boolean => LiteralExpression(boolean ? SyntaxKind.TrueLiteralExpression : SyntaxKind.FalseLiteralExpression),
            string text => LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(text)),
            Enum enumeration => CastExpression
            (
                ConvertToTypeSyntax(enumeration.GetType()),
                ConvertToLiteralExpression(Convert.ToInt32(enumeration))
            ),
            _ => throw new ArgumentException(Resources.SyntaxFactoryBase_UnsupportedLiteral, nameof(value))
        };

        /// <summary>
        /// Creates an attribute with named initializers and constructor arguments converted to literals.
        /// </summary>
#if DEBUG
        internal
#endif
        protected AttributeSyntax CreateAttribute(Type attributeType, IReadOnlyCollection<object?>? constructorArguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null)
        {
            AttributeSyntax attribute = Attribute
            (
                (NameSyntax) ConvertToTypeSyntax(attributeType)
            );

            List<AttributeArgumentSyntax> arguments = [];

            if (constructorArguments?.Count > 0)
                arguments.AddRange
                (
                    constructorArguments.Select
                    (
                        argument => AttributeArgument
                        (
                            ConvertToLiteralExpression(argument)
                        )
                    )
                );

            if (initializers?.Count > 0)
                arguments.AddRange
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

            return attribute.WithArgumentList
            (
                AttributeArgumentList
                (
                    SeparatedList(arguments)
                )
            );
        }

        /// <summary>
        /// Creates an object with the supplied constructor arguments and initializer.
        /// </summary>
#if DEBUG
        internal
#endif
        protected ObjectCreationExpressionSyntax CreateObject(Type type, IReadOnlyCollection<ExpressionSyntax>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null)
        {
            ObjectCreationExpressionSyntax objectCreation = ObjectCreationExpression
            (
                ConvertToTypeSyntax(type)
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

        /// <summary>
        /// Gets the compilation context shared by this factory and the syntax factories built on it.
        /// </summary>
        public CompilationContext CompilationContext { get; } = compilationContext;
    }
}
