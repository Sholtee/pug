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
    using Lexer;

    /// <summary>
    /// Represents a parsed, composed Pug document.
    /// </summary>
    internal sealed class Document(IEnumerable<UsingToken> usings, Block body, DocType? docType)
    {
        #region Private
        /// <summary>
        /// Infers the extension from a single static SVG or plist root with no other visible content.
        /// </summary>
        private bool TryGetSingleRootExtension([NotNullWhen(true)] out string? extension)
        {
            string? candidate = null;
            extension = Scan(Body) ? candidate : null;
            return extension is not null;

            bool Scan(Block block)
            {
                foreach (Node node in block.Nodes)
                {
                    switch (node)
                    {
                        case DoctypeNode or CodeNode or MixinDeclarationNode or CommentNode { IsRendered: false } or TextNode { IsWhitespace: true }:
                            break;

                        // A pipe emits its contents directly, including interpolated tags.
                        case OutputNode output:
                            if (!Scan(output.Content))
                                return false;
                            break;

                        case ElementNode { StaticName: "svg" } when candidate is null:
                            candidate = ".svg";
                            break;

                        case ElementNode { StaticName: "plist" } when candidate is null:
                            candidate = ".plist";
                            break;

                        default:
                            return false;
                    }
                }
                return true;
            }
        }
        #endregion

        /// <summary>
        /// Gets the imported namespaces in ordinal order.
        /// </summary>
        public IReadOnlyList<CSharpSyntax<NameSyntax>> Usings { get; } =
        [
            .. usings
                .OrderBy(static import => import.NormalizedName, StringComparer.Ordinal)
                .Select(static import => import.Value)
        ];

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
            get => field ??= DocType switch
            {
                { Name: "html", PublicId: not null } => ".xhtml",
                { Name: "plist" } => ".plist",
                { Name: string name } when name.Equals("svg", StringComparison.OrdinalIgnoreCase) => ".svg",
                { Mode: DocumentMode.Xml } or null when TryGetSingleRootExtension(out string? extension) => extension,
                { Mode: DocumentMode.Xml } => ".xml",
                _ => ".html"
            };
        }
    }
}
