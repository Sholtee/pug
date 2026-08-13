/********************************************************************************
* Nodes.cs                                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    /// <summary>
    /// Identifies the PUG source that introduced an intermediate node.
    /// </summary>
    internal readonly record struct PugSourceSpan(SourceDocument? Document, SourceLocation Start, SourceLocation End)
    {
        /// <summary>
        /// Creates a source span from a lexer token.
        /// </summary>
        public static PugSourceSpan From(Token token) => new(token.Document, token.Start, token.End);
    }

    /// <summary>
    /// Represents a parsed, composed PUG document.
    /// </summary>
    internal sealed record PugDocument(IReadOnlyList<NameSyntax> Usings, PugBlock Body);

    /// <summary>
    /// Represents an ordered block of PUG nodes.
    /// </summary>
    internal sealed record PugBlock(IReadOnlyList<PugNode> Nodes)
    {
        /// <summary>
        /// Gets an empty block.
        /// </summary>
        public static PugBlock Empty { get; } = new([]);
    }

    /// <summary>
    /// Base type for PUG document nodes.
    /// </summary>
    internal abstract record PugNode(PugSourceSpan Source);
}
