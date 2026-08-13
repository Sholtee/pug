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
    internal enum PugTextMode
    {
        Inline,
        InterpolatedTag,
        Pipeless
    }

    /// <summary>
    /// Represents literal output.
    /// </summary>
    internal sealed record PugTextNode(PugSourceSpan Source, string Value) : PugNode(Source)
    {
        /// <summary>
        /// Creates a literal-output node from a text token.
        /// </summary>
        public static PugTextNode Parse(TextToken token) => new(PugSourceSpan.From(token), token.Value);
    }

    /// <summary>
    /// Represents an expression rendered into the output.
    /// </summary>
    internal sealed record PugExpressionNode(PugSourceSpan Source, ExpressionSyntax Expression, bool MustEscape) : PugNode(Source)
    {
        /// <summary>
        /// Creates a rendered-expression node.
        /// </summary>
        public static PugExpressionNode Parse(RenderedValueToken token) => new
        (
            PugSourceSpan.From(token),
            token.Expression,
            token.MustEscape
        );
    }

    /// <summary>
    /// Represents a PUG output statement such as piped text.
    /// </summary>
    internal sealed record PugOutputNode(PugSourceSpan Source, PugBlock Content) : PugNode(Source)
    {
        /// <summary>
        /// Parses a piped output statement.
        /// </summary>
        public static PugOutputNode Parse(PugParser parser, PipeToken token) => new
        (
            PugSourceSpan.From(token),
            ParseContent(parser, PugTextMode.Inline)
        );

        /// <summary>
        /// Parses an ordered output sequence in the requested lexer text mode.
        /// </summary>
        public static PugBlock ParseContent(PugParser parser, PugTextMode mode)
        {
            List<PugNode> content = [];

            while (parser.HasCurrent)
            {
                switch (parser.Current)
                {
                    case PipelessTextToken text when mode is PugTextMode.Pipeless:
                        parser.Consume<PipelessTextToken>();
                        content.Add(PugTextNode.Parse(text));
                        break;

                    case TagInterpolationTextToken text when mode is PugTextMode.InterpolatedTag:
                        parser.Consume<TagInterpolationTextToken>();
                        content.Add(PugTextNode.Parse(text));
                        break;

                    case TextToken text when mode is PugTextMode.Inline && text is not (PipelessTextToken or TagInterpolationTextToken):
                        parser.Consume<TextToken>();
                        content.Add(PugTextNode.Parse(text));
                        break;

                    case TextInterpolationToken expression:
                        parser.Consume<TextInterpolationToken>();
                        content.Add(PugExpressionNode.Parse(expression));
                        break;

                    case StartTagInterpolationToken start when mode is not PugTextMode.InterpolatedTag:
                        parser.Consume<StartTagInterpolationToken>();
                        content.Add(PugElementNode.ParseInterpolated(parser, start));
                        break;

                    default:
                        return content.Count is 0
                            ? PugBlock.Empty
                            : new PugBlock(content.ToArray());
                }
            }

            return content.Count is 0
                ? PugBlock.Empty
                : new PugBlock(content);
        }
    }
}
