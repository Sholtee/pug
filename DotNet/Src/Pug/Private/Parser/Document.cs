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
    internal sealed class Document(IEnumerable<NameSyntax> usings, Block body, DocType? docType)
    {
        /// <summary>
        /// Gets the imported namespaces in ordinal order.
        /// </summary>
        public IReadOnlyList<NameSyntax> Usings { get; } = [.. usings.OrderBy(static @using => @using.ToFullString(), StringComparer.Ordinal)];

        /// <summary>
        /// Gets the effective document type, or <see langword="null"/> when none was declared or inferred.
        /// </summary>
        public DocType? DocType { get; } = docType;

        /// <summary>
        /// Gets the document body.
        /// </summary>
        public Block Body { get; } = body;
    }

    internal static class DocumentExtensions
    {
        extension(Document document)
        {
            /// <summary>
            /// Gets the filename extension inferred from the doctype and root element.
            /// </summary>
            public string OutputExtension
            {
                get
                {
                    return document.DocType switch
                    {
                        { Name: "html", PublicId: not null } => ".xhtml",
                        { Name: "plist" } => ".plist",
                        { Name: string name } when name.Equals("svg", StringComparison.OrdinalIgnoreCase) => ".svg",
                        { Mode: DocumentMode.Xml } or null when HasSingleSvgRoot(document.Body.Nodes) => ".svg",
                        { Mode: DocumentMode.Xml } => ".xml",
                        _ => ".html"
                    };

                    static bool HasSingleSvgRoot(IEnumerable<Node> nodes)
                    {
                        bool found = false;
                        foreach (Node node in nodes)
                        {
                            if (node is DoctypeNode or MixinDeclarationNode or CommentNode { IsRendered: false })
                                continue;

                            if (found || node is not ElementNode { StaticName: "svg" })
                                return false;

                            found = true;
                        }

                        return found;
                    }
                }
            }
        }
    }
}
