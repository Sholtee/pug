/********************************************************************************
* Document.cs                                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    /// <summary>
    /// Represents a parsed, composed Pug document.
    /// </summary>
    internal sealed record Document
    {
        public Document(IEnumerable<NameSyntax> usings, Block body, DocType? docType)
        {
            Usings = [.. usings.OrderBy(static @using => @using.ToFullString(), StringComparer.Ordinal)];
            Body = body;
            DocType = docType;
        }

        /// <summary>
        /// Gets the imported namespaces in ordinal order.
        /// </summary>
        public IReadOnlyList<NameSyntax> Usings { get; }

        /// <summary>
        /// Gets the effective document type, or <see langword="null"/> when none was declared or inferred.
        /// </summary>
        public DocType? DocType { get; }

        /// <summary>
        /// Gets the document body.
        /// </summary>
        public Block Body { get; }
    }
}
