/********************************************************************************
* DocType.cs                                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Parser
{
    /// <summary>
    /// Describes how a document type affects markup rendering.
    /// </summary>
    internal enum DocumentMode
    {
        NonTerse,
        Html,
        Xml
    }

    /// <summary>
    /// Represents a parsed document type declaration.
    /// </summary>
    /// <param name="Name">The document type name.</param>
    /// <param name="PublicId">The public identifier.</param>
    /// <param name="SystemId">The system identifier.</param>
    /// <param name="Mode">The associated markup-rendering mode.</param>
    internal sealed record DocType(string Name, string? PublicId, string? SystemId, DocumentMode Mode)
    {
        /// <summary>
        /// Gets the XHTML 1.1 document type.
        /// </summary>
        public static DocType Xhtml11 { get; } = new
        (
            "html",
            "-//W3C//DTD XHTML 1.1//EN",
            "http://www.w3.org/TR/xhtml11/DTD/xhtml11.dtd",
            DocumentMode.NonTerse
        );

        /// <summary>
        /// Gets the XHTML Basic 1.1 document type.
        /// </summary>
        public static DocType Basic { get; } = new
        (
            "html",
            "-//W3C//DTD XHTML Basic 1.1//EN",
            "http://www.w3.org/TR/xhtml-basic/xhtml-basic11.dtd",
            DocumentMode.NonTerse
        );

        /// <summary>
        /// Gets the XHTML 1.0 Frameset document type.
        /// </summary>
        public static DocType Frameset { get; } = new
        (
            "html",
            "-//W3C//DTD XHTML 1.0 Frameset//EN",
            "http://www.w3.org/TR/xhtml1/DTD/xhtml1-frameset.dtd",
            DocumentMode.NonTerse
        );

        /// <summary>
        /// Gets the HTML document type.
        /// </summary>
        public static DocType Html { get; } = new("html", null, null, DocumentMode.Html);

        /// <summary>
        /// Gets the XHTML Mobile 1.2 document type.
        /// </summary>
        public static DocType Mobile { get; } = new
        (
            "html",
            "-//WAPFORUM//DTD XHTML Mobile 1.2//EN",
            "http://www.openmobilealliance.org/tech/DTD/xhtml-mobile12.dtd",
            DocumentMode.NonTerse
        );

        /// <summary>
        /// Gets the Apple property-list document type.
        /// </summary>
        public static DocType Plist { get; } = new
        (
            "plist",
            "-//Apple//DTD PLIST 1.0//EN",
            "http://www.apple.com/DTDs/PropertyList-1.0.dtd",
            DocumentMode.NonTerse
        );

        /// <summary>
        /// Gets the XHTML 1.0 Strict document type.
        /// </summary>
        public static DocType Strict { get; } = new
        (
            "html",
            "-//W3C//DTD XHTML 1.0 Strict//EN",
            "http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd",
            DocumentMode.NonTerse
        );

        /// <summary>
        /// Gets the XHTML 1.0 Transitional document type.
        /// </summary>
        public static DocType Transitional { get; } = new
        (
            "html",
            "-//W3C//DTD XHTML 1.0 Transitional//EN",
            "http://www.w3.org/TR/xhtml1/DTD/xhtml1-transitional.dtd",
            DocumentMode.NonTerse
        );

        /// <summary>
        /// Gets the XML declaration type.
        /// </summary>
        public static DocType Xml { get; } = new("xml", null, null, DocumentMode.Xml);

        /// <summary>
        /// Infers terse HTML from a static html root, or returns null for an untyped document.
        /// </summary>
        public static DocType? Infer(Block body)
        {
            foreach (Node node in body.Nodes)
            {
                // Inheritance can prepend mixin declarations to the layout's root element.
                if (node is MixinDeclarationNode or CommentNode { IsRendered: false })
                    continue;

                return node is ElementNode { StaticName: "html" } ? Html : null;
            }

            return null;
        }

        /// <summary>
        /// Resolves a document type shortcut, creating a custom type when the value is not well known.
        /// </summary>
        public static DocType Parse(string value) => value.ToUpperInvariant() switch
        {
            "" or "HTML" => Html,
            "XML" => Xml,
            "TRANSITIONAL" => Transitional,
            "STRICT" => Strict,
            "FRAMESET" => Frameset,
            "1.1" => Xhtml11,
            "BASIC" => Basic,
            "MOBILE" => Mobile,
            "PLIST" => Plist,
            _ => new DocType(value, null, null, DocumentMode.NonTerse)
        };
    }
}
