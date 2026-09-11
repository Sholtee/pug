/********************************************************************************
* Nodes.cs                                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Base type for PUG document nodes.
    /// </summary>
    internal abstract record Node(SourceSpan Source);
}
