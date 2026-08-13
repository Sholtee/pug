/********************************************************************************
* Nodes.Mixin.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a mixin declaration.
    /// </summary>
    internal sealed record PugMixinDeclarationNode(PugSourceSpan Source, string Name, ParameterListSyntax? Parameters, PugBlock Body) : PugNode(Source)
    {
        /// <summary>
        /// Parses a mixin declaration after its introducing token has been consumed.
        /// </summary>
        public static PugMixinDeclarationNode Parse(PugParser parser, MixinToken token) => new
        (
            PugSourceSpan.From(token),
            token.Name,
            token.InputList,
            parser.ParseRequiredBody(token)
        );
    }

    /// <summary>
    /// Represents a mixin invocation and its optional caller block.
    /// </summary>
    internal sealed record PugMixinCallNode(PugSourceSpan Source, string Name, ArgumentListSyntax? Arguments, PugBlock Body) : PugNode(Source)
    {
        /// <summary>
        /// Parses a mixin invocation after its introducing token has been consumed.
        /// </summary>
        public static PugMixinCallNode Parse(PugParser parser, CallToken token) => new
        (
            PugSourceSpan.From(token),
            token.Name,
            token.InputList,
            parser.ParseOptionalBody()
        );
    }
}
