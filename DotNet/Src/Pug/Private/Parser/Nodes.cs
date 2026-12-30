/********************************************************************************
* Nodes.cs                                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Base type for Pug document nodes.
    /// </summary>
    internal abstract record Node(SourceSpan Source);

    /// <summary>
    /// A text value or interpolated element in a text body.
    /// </summary>
    internal closed record TextBodyNode(SourceSpan Source) : Node(Source)
    {
        /// <summary>
        /// Parses text values and interpolated elements up to the next layout token or closing bracket.
        /// </summary>
        public static IReadOnlyList<TextBodyNode> ParseNodes(Parser parser)
        {
            List<TextBodyNode> content = [];

            while (true)
            {
                switch (parser.Current)
                {
                    // Discard the partial body with its statement on a lexer error.
                    case ErrorToken error:
                        parser.Unexpected(error);
                        break;

                    case TextToken text:
                        parser.Consume<TextToken>();
                        content.Add
                        (
                            TextNode.Parse(text)
                        );
                        break;

                    case TextInterpolationToken expression:
                        parser.Consume<TextInterpolationToken>();
                        content.Add
                        (
                            TextNode.Parse(expression)
                        );
                        break;

                    case StartTagInterpolationToken start:
                        parser.Consume<StartTagInterpolationToken>();
                        content.Add
                        (
                            ElementNode.ParseInterpolated(parser, start)
                        );
                        break;

                    default:
                        return content;
                }
            }
        }

        /// <summary>
        /// Groups the parsed text nodes into a block for an element or output statement.
        /// </summary>
        public static Block ParseBlock(Parser parser) => ParseNodes(parser) is { Count: > 0 } content
            ? new Block(content)
            : Block.Empty;
    }
}
