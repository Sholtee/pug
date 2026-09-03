/********************************************************************************
* Nodes.Mixin.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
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
        /// Parses a mixin declaration after its introducing token has been consumed.
        /// </summary>
        public static MixinDeclarationNode Parse(Parser parser, MixinToken token) => new
        (
            SourceSpan.From(token),
            token.Name,
            token.InputList,
            parser.ParseRequiredBody(token)
        );
    }

    /// <summary>
    /// Represents a mixin invocation and its optional caller block.
    /// </summary>
    internal sealed record MixinCallNode(SourceSpan Source, string Name, ArgumentListSyntax? Arguments, Block Body) : Node(Source)
    {
        /// <summary>
        /// Parses a mixin invocation after its introducing token has been consumed.
        /// </summary>
        public static MixinCallNode Parse(Parser parser, CallToken token) => new
        (
            SourceSpan.From(token),
            token.Name,
            token.InputList,
            parser.ParseOptionalBody()
        );
    }
}
