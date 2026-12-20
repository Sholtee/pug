/********************************************************************************
* Lowerers.cs                                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using CodeAnalysis;

    /// <summary>
    /// Provides shared Roslyn construction operations for syntax lowerers.
    /// </summary>
    internal abstract class LowererBase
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
        /// Converts a supported constant to a C# literal expression.
        /// </summary>
#if DEBUG
        internal
#endif
        protected static ExpressionSyntax CreateLiteral(LoweringContext context, LiteralValue value) => SyntaxFactoryHelpers.CreateLiteral(context.DependencyCollector, value);

        /// <summary>
        /// Creates a typed array expression, using <c>Array.Empty&lt;T&gt;()</c> for empty input.
        /// </summary>
#if DEBUG
        internal
#endif
        protected static ExpressionSyntax CreateArray(LoweringContext context, Type elementType, IEnumerable<ExpressionSyntax> elements) =>
            SyntaxFactoryHelpers.CreateArray(context.DependencyCollector, elementType, elements);

        /// <summary>
        /// Creates an object with the supplied constructor arguments and initializer.
        /// </summary>
#if DEBUG
        internal
#endif
        protected static ObjectCreationExpressionSyntax CreateObject(LoweringContext context, Type type, IReadOnlyCollection<ExpressionSyntax>? arguments = null, IReadOnlyDictionary<string, ExpressionSyntax>? initializers = null) =>
            SyntaxFactoryHelpers.CreateObject(context.DependencyCollector, type, arguments, initializers);

        /// <summary>
        /// Declares a local variable with the supplied initializer.
        /// </summary>
        protected static LocalDeclarationStatementSyntax CreateLocal(TypeSyntax type, SyntaxToken name, ExpressionSyntax value) => LocalDeclarationStatement
        (
            VariableDeclaration
            (
                type,
                SingletonSeparatedList
                (
                    VariableDeclarator
                    (
                        name,
                        null,
                        EqualsValueClause(value)
                    )
                )
            )
        );

        /// <summary>
        /// Creates a statement that invokes a named method on the supplied target.
        /// </summary>
#if DEBUG
        internal
#endif
        protected static ExpressionStatementSyntax CreateCall(ExpressionSyntax target, string method, params IEnumerable<ExpressionSyntax> arguments) =>
            ExpressionStatement
            (
                CreateInvocation(target, method, arguments)
            );

        /// <summary>
        /// Creates an invocation expression for a named member of the target.
        /// </summary>
        protected static InvocationExpressionSyntax CreateInvocation(ExpressionSyntax target, string method, params IEnumerable<ExpressionSyntax> arguments) =>
            InvocationExpression
            (
                target.AccessMember(method),
                ArgumentList
                (
                    SeparatedList
                    (
                        arguments.Select(Argument)
                    )
                )
            );
    }
}
