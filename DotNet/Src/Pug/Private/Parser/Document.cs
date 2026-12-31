/********************************************************************************
* Document.cs                                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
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

        /// <summary>
        /// Gets the filename extension inferred from the doctype and root element.
        /// </summary>
        public string OutputExtension
        {
            get
            {
                return field ??= DocType switch
                {
                    { Name: "html", PublicId: not null } => ".xhtml",
                    { Name: "plist" } => ".plist",
                    { Name: string name } when name.Equals("svg", StringComparison.OrdinalIgnoreCase) => ".svg",
                    { Mode: DocumentMode.Xml } or null when TryGetSingleRootExtension(Body.Nodes, out string? extension) => extension,
                    { Mode: DocumentMode.Xml } => ".xml",
                    _ => ".html"
                };

                static bool TryGetSingleRootExtension(IEnumerable<Node> nodes, [NotNullWhen(true)] out string? extension)
                {
                    ElementNode? root = null;
                    foreach (Node node in nodes)
                    {
                        if (node is DoctypeNode or CodeNode or MixinDeclarationNode or CommentNode { IsRendered: false })
                            continue;

                        if (root is not null || node is not ElementNode element)
                        {
                            extension = null;
                            return false;
                        }

                        root = element;
                    }

                    extension = root?.StaticName switch
                    {
                        "svg" => ".svg",
                        "plist" => ".plist",
                        _ => null
                    };
                    return extension is not null;
                }
            }
        }
    }
}
