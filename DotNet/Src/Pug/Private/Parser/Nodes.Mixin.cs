/********************************************************************************
* Nodes.Mixin.cs                                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Base type for mixin declarations, calls and caller-block placeholders.
    /// </summary>
    internal abstract record MixinNode(SourceSpan Source) : Node(Source)
    {
        /// <summary>
        /// Tracks enclosing mixin declarations that can supply a caller block.
        /// </summary>
        protected sealed class State
        {
            public int Depth { get; set; }
        }
    }

    /// <summary>
    /// Represents a mixin declaration.
    /// </summary>
    internal sealed record MixinDeclarationNode(SourceSpan Source, string Name, ParameterListSyntax? Parameters, Block Body) : MixinNode(Source)
    {
        /// <summary>
        /// Gets parameters together with their original source spans.
        /// </summary>
        public IReadOnlyList<CSharpSyntax<ParameterSyntax>> SourceParameters { get; init; } = [];

        /// <summary>
        /// Parses a mixin declaration after its introducing token has been consumed.
        /// </summary>
        public static MixinDeclarationNode Parse(Parser parser, MixinToken token)
        {
            State state = parser.GetOrCreateState<State>();
            Block body;

            state.Depth++;
            try
            {
                body = parser.ParseRequiredBody(token);
            }
            finally
            {
                // Recovery can resume in an enclosing declaration or outside all mixins.
                state.Depth--;
            }

            return new MixinDeclarationNode(token.SourceSpan, token.Name, token.InputList, body)
            {
                SourceParameters = token.SourceParameters
            };
        }
    }

    /// <summary>
    /// Represents a mixin invocation and its optional caller block.
    /// </summary>
    internal sealed record MixinCallNode(SourceSpan Source, string Name, ArgumentListSyntax? Arguments, Block Body) : MixinNode(Source)
    {
        /// <summary>
        /// Gets call arguments together with their original source spans.
        /// </summary>
        public IReadOnlyList<CSharpSyntax<ArgumentSyntax>> SourceArguments { get; init; } = [];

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
            SourceArguments = token.SourceArguments
        };
    }

    /// <summary>
    /// Represents the special mixin caller-block output statement.
    /// </summary>
    internal sealed record MixinBlockNode(SourceSpan Source) : MixinNode(Source)
    {
        /// <summary>
        /// Parses a mixin caller-block output statement.
        /// </summary>
        public static MixinBlockNode Parse(Parser parser, MixinBlockToken token)
        {
            if (!parser.TryGetState(out State? state) || state.Depth is 0)
                parser.Unexpected(token);

            return new MixinBlockNode(token.SourceSpan);
        }
    }
}
