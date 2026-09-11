/********************************************************************************
* Nodes.Mixin.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Represents a mixin declaration.
    /// </summary>
    internal sealed record MixinDeclarationNode(SourceSpan Source, string Name, ParameterListSyntax? Parameters, Block Body) : Node(Source)
    {
        /// <summary>
        /// Gets parameter default expressions together with their original source spans.
        /// </summary>
        public IReadOnlyList<CSharpSyntax<ExpressionSyntax>?> ParameterDefaults { get; init; } = [];

        /// <summary>
        /// Parses a mixin declaration after its introducing token has been consumed.
        /// </summary>
        public static MixinDeclarationNode Parse(Parser parser, MixinToken token) => new
        (
            token.SourceSpan,
            token.Name,
            token.InputList,
            parser.ParseRequiredBody(token)
        )
        {
            ParameterDefaults = token.ParameterDefaults
        };
    }

    /// <summary>
    /// Represents a mixin invocation and its optional caller block.
    /// </summary>
    internal sealed record MixinCallNode(SourceSpan Source, string Name, ArgumentListSyntax? Arguments, Block Body) : Node(Source)
    {
        /// <summary>
        /// Gets call argument expressions together with their original source spans.
        /// </summary>
        public IReadOnlyList<CSharpSyntax<ExpressionSyntax>> ArgumentExpressions { get; init; } = [];

        /// <summary>
        /// Parses a mixin invocation after its introducing token has been consumed.
        /// </summary>
        public static MixinCallNode Parse(Parser parser, CallToken token) => new
        (
            token.SourceSpan,
            token.Name,
            token.InputList,
            parser.ParseOptionalBody()
        )
        {
            ArgumentExpressions = token.ArgumentExpressions
        };
    }
}
