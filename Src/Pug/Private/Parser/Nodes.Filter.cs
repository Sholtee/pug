/********************************************************************************
* Nodes.Filter.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Represents a named filter invocation.
    /// </summary>
    internal sealed record FilterNode(SourceSpan Source, string Name, IReadOnlyList<ElementAttribute> Arguments, Block Content) : Node(Source)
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
                SourceSpan.From(token),
                token.Value,
                arguments,
                parser.TryConsume<StartPipelessTextToken>(out _) ? OutputNode.ParseContent(parser, TextMode.Pipeless) : Block.Empty
            );
        }
    }
}
