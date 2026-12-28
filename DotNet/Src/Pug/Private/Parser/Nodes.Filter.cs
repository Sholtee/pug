/********************************************************************************
* Nodes.Filter.cs                                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Represents a named filter invocation.
    /// </summary>
    internal sealed record FilterNode(SourceSpan Source, string Name, IReadOnlyList<ElementAttribute> Arguments, IReadOnlyList<TextBodyNode> Content) : Node(Source)
    {
        /// <summary>
        /// Parses a filter invocation after its introducing token has been consumed.
        /// </summary>
        public static FilterNode Parse(Parser parser, FilterToken token)
        {
            List<ElementAttribute> arguments = [];

            if (parser.TryConsume<StartAttributesToken>(out _))
            {
                while (parser.Current is AttributeToken argument)
                {
                    parser.Consume<AttributeToken>();
                    arguments.Add(ElementAttribute.ParseFilterArgument(argument));
                }

                parser.Consume<EndAttributesToken>();
            }

            return new FilterNode
            (
                token.SourceSpan,
                token.Value,
                arguments,
                parser.TryConsume<StartPipelessTextToken>(out _) ? TextBodyNode.ParseNodes(parser, TextMode.Pipeless) : []
            );
        }
    }
}
