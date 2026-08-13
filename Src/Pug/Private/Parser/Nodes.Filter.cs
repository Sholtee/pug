/********************************************************************************
* Nodes.Filter.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a filter invocation pending a filter-specific lowering contract.
    /// </summary>
    internal sealed record PugFilterNode(PugSourceSpan Source, string Name, IReadOnlyList<PugAttribute> Arguments, PugBlock Content) : PugNode(Source)
    {
        /// <summary>
        /// Parses a filter invocation after its introducing token has been consumed.
        /// </summary>
        public static PugFilterNode Parse(PugParser parser, FilterToken token)
        {
            List<PugAttribute> arguments = [];

            if (parser.TryConsume<StartAttributesToken>(out _))
            {
                while (parser.Current is AttributeToken argument)
                {
                    parser.Consume<AttributeToken>();
                    arguments.Add(PugAttribute.Parse(argument));
                }

                parser.Consume<EndAttributesToken>();
            }

            return new PugFilterNode
            (
                PugSourceSpan.From(token),
                token.Value,
                arguments,
                parser.TryConsume<StartPipelessTextToken>(out _)
                    ? PugOutputNode.ParseContent(parser, PugTextMode.Pipeless)
                    : PugBlock.Empty
            );
        }
    }
}
