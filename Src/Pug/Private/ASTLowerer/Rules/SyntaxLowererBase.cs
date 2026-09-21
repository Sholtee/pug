/********************************************************************************
* SyntaxLowererBase.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.ASTLowerer
{
    using CodeAnalysis;

    /// <summary>
    /// Provides shared Roslyn construction operations for syntax lowerers.
    /// </summary>
    internal abstract class SyntaxLowererBase
    {
        /// <summary>
        /// Converts a <see cref="Type"/> to Roslyn's <see cref="TypeSyntax"/>.
        /// </summary>
        /// <remarks>
        /// Nested generic types retain their enclosing type, while non-nested types are qualified through either
        /// <c>global::</c> or the alias assigned by the dependency collector.
        /// </remarks>
#if DEBUG
        internal
#endif
        protected static TypeSyntax CreateType(LoweringContext context, Type type) => SyntaxFactoryHelpers.CreateType(context.DependencyCollector, type);

        /// <summary>
        /// Converts a generic <see cref="Type"/> to Roslyn's <see cref="TypeSyntax"/> using the supplied type arguments.
        /// </summary>
#if DEBUG
        internal
#endif
        protected static TypeSyntax CreateType(LoweringContext context, Type type, params IReadOnlyList<TypeSyntax> typeArguments) =>
            SyntaxFactoryHelpers.CreateType(context.DependencyCollector, type, typeArguments);

        /// <summary>
        /// Converts an object representing a supported constant to a C# literal expression.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="value"/> is not a supported literal value.</exception>
#if DEBUG
        internal
#endif
        protected static ExpressionSyntax CreateLiteral(LoweringContext context, object? value) => SyntaxFactoryHelpers.CreateLiteral(context.DependencyCollector, value);

        /// <summary>
        /// Creates an array with the supplied element type and initializer expressions.
        /// </summary>
#if DEBUG
        internal
#endif
        protected static ArrayCreationExpressionSyntax CreateArray(LoweringContext context, Type elementType, IEnumerable<ExpressionSyntax> elements) =>
            SyntaxFactoryHelpers.CreateArray(context.DependencyCollector, elementType, elements);

        /// <summary>
        /// Creates an attribute with named initializers and constructor arguments converted to literals.
        /// </summary>
#if DEBUG
        internal
#endif
        protected static AttributeSyntax CreateAttribute(LoweringContext context, Type type, IReadOnlyCollection<object?>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null) =>
            SyntaxFactoryHelpers.CreateAttribute(context.DependencyCollector, type, arguments, initializers);

        /// <summary>
        /// Creates an object with the supplied constructor arguments and initializer.
        /// </summary>
#if DEBUG
        internal
#endif
        protected static ObjectCreationExpressionSyntax CreateObject(LoweringContext context, Type type, IReadOnlyCollection<ExpressionSyntax>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null) =>
            SyntaxFactoryHelpers.CreateObject(context.DependencyCollector, type, arguments, initializers);
    }
}
