/********************************************************************************
* Nodes.Output.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    /// <summary>
    /// Identifies the lexer text mode consumed by an output sequence.
    /// </summary>
    internal enum TextMode
    {
        Inline,
        InterpolatedTag,
        Pipeless
    }

    /// <summary>
    /// Represents literal output.
    /// </summary>
    internal sealed record TextNode(SourceSpan Source, string Value) : Node(Source)
    {
        /// <summary>
        /// Creates a literal-output node from a text token.
        /// </summary>
        public static TextNode Parse(TextToken token) => new(SourceSpan.From(token), token.Value);
    }

    /// <summary>
    /// Represents an expression rendered into the output.
    /// </summary>
    internal sealed record ExpressionNode(SourceSpan Source, ExpressionSyntax Expression, bool MustEscape) : Node(Source)
    {
        /// <summary>
        /// Creates a rendered-expression node.
        /// </summary>
        public static ExpressionNode Parse(RenderedValueToken token) => new
        (
            SourceSpan.From(token),
            token.Expression,
            token.MustEscape
        );
    }

    /// <summary>
    /// Represents a PUG output statement such as piped text.
    /// </summary>
    internal sealed record OutputNode(SourceSpan Source, Block Content) : Node(Source)
    {
        /// <summary>
        /// Parses a piped output statement.
        /// </summary>
        public static OutputNode Parse(Parser parser, PipeToken token) => new
        (
            SourceSpan.From(token),
            ParseContent(parser, TextMode.Inline)
        );

        /// <summary>
        /// Parses an ordered output sequence in the requested lexer text mode.
        /// </summary>
        public static Block ParseContent(Parser parser, TextMode mode)
        {
            List<Node> content = [];

            while (parser.HasCurrent)
            {
                switch (parser.Current)
                {
                    case PipelessTextToken text when mode is TextMode.Pipeless:
                        parser.Consume<PipelessTextToken>();
                        content.Add(TextNode.Parse(text));
                        break;

                    case TagInterpolationTextToken text when mode is TextMode.InterpolatedTag:
                        parser.Consume<TagInterpolationTextToken>();
                        content.Add(TextNode.Parse(text));
                        break;

                    case TextToken text when mode is TextMode.Inline && text is not (PipelessTextToken or TagInterpolationTextToken):
                        parser.Consume<TextToken>();
                        content.Add(TextNode.Parse(text));
                        break;

                    case TextInterpolationToken expression:
                        parser.Consume<TextInterpolationToken>();
                        content.Add(ExpressionNode.Parse(expression));
                        break;

                    case StartTagInterpolationToken start when mode is not TextMode.InterpolatedTag:
                        parser.Consume<StartTagInterpolationToken>();
                        content.Add(ElementNode.ParseInterpolated(parser, start));
                        break;

                    default:
                        goto Return;
                }
            }

        Return:
            return content.Count is 0 ? Block.Empty : new Block(content);
        }
    }
}
