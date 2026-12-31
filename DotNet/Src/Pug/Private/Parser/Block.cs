/********************************************************************************
* Block.cs                                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;

namespace Pug.Parser
{
    /// <summary>
    /// Represents an ordered block of Pug nodes.
    /// </summary>
    internal sealed record Block(params IReadOnlyList<Node> Nodes)
    {
        /// <summary>
        /// Gets an empty block.
        /// </summary>
        public static Block Empty { get; } = new();

        /// <summary>
        /// Gets whether the block contains a node other than whitespace-only literal text.
        /// </summary>
        public bool HasMeaningfulContent { get; } = Nodes.Any
        (
            static node => node is not TextNode { IsWhitespace: true }
        );
    }
}
