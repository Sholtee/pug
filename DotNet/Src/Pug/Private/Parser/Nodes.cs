/********************************************************************************
* Nodes.cs                                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Base type for PUG document nodes.
    /// </summary>
    internal abstract record Node(SourceSpan Source);

    /// <summary>
    /// A text value or interpolated element in a text body.
    /// </summary>
    internal closed record TextBodyNode(SourceSpan Source) : Node(Source);
}
