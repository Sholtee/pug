/********************************************************************************
* Block.cs                                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Parser
{
    /// <summary>
    /// Represents an ordered block of PUG nodes.
    /// </summary>
    internal sealed record Block(params IReadOnlyList<Node> Nodes)
    {
        /// <summary>
        /// Gets an empty block.
        /// </summary>
        public static Block Empty { get; } = new();
    }
}
