/********************************************************************************
* Nodes.cs                                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Identifies the PUG source that introduced an intermediate node.
    /// </summary>
    internal readonly record struct SourceSpan(SourceDocument? Document, SourceLocation Start, SourceLocation End)
    {
        /// <summary>
        /// Creates a source span from a lexer token.
        /// </summary>
        public static SourceSpan From(Token token) => new(token.Document, token.Start, token.End);
    }

    /// <summary>
    /// Represents a parsed, composed PUG document.
    /// </summary>
    internal sealed record Document
    {
        public Document(IReadOnlyList<NameSyntax> usings, Block body)
        {
            Usings = [.. usings.OrderBy(static @using => @using.ToFullString(), StringComparer.Ordinal)];
            Body = body;
        }

        /// <summary>
        /// Gets the imported namespaces in ordinal order.
        /// </summary>
        public IReadOnlyList<NameSyntax> Usings { get; }

        /// <summary>
        /// Gets the document body.
        /// </summary>
        public Block Body { get; }
    }

    /// <summary>
    /// Represents an ordered block of PUG nodes.
    /// </summary>
    internal sealed record Block(IReadOnlyList<Node> Nodes)
    {
        /// <summary>
        /// Gets an empty block.
        /// </summary>
        public static Block Empty { get; } = new([]);
    }

    /// <summary>
    /// Base type for PUG document nodes.
    /// </summary>
    internal abstract record Node(SourceSpan Source);
}
