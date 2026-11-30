/********************************************************************************
* Nodes.Statements.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Represents a document type declaration.
    /// </summary>
    internal sealed record DoctypeNode(SourceSpan Source, DocType Type) : Node(Source)
    {
        /// <summary>
        /// Parses a document type declaration.
        /// </summary>
        public static DoctypeNode Parse(Parser parser, DoctypeToken token) => new(token.SourceSpan, parser.AcceptDoctype(token));
    }

    /// <summary>
    /// Represents a rendered or silent PUG comment.
    /// </summary>
    internal sealed record CommentNode(SourceSpan Source, string Value, bool IsRendered) : Node(Source)
    {
        /// <summary>
        /// Parses a comment and records whether it should be rendered.
        /// </summary>
        public static CommentNode Parse(CommentToken token) => new
        (
            token.SourceSpan,
            token.Value,
            IsRendered: token switch
            {
                RenderedCommentToken => true,
                SilentCommentToken => false
            }
        );
    }

    /// <summary>
    /// Represents unbuffered C# statements.
    /// </summary>
    internal sealed record CodeNode(SourceSpan Source, IReadOnlyList<CSharpSyntax<StatementSyntax>> Statements) : Node(Source)
    {
        /// <summary>
        /// Parses an unbuffered code token.
        /// </summary>
        public static CodeNode Parse(UnbufferedCodeToken token) => new(token.SourceSpan, token.Statements);
    }

    /// <summary>
    /// Represents a PUG while loop.
    /// </summary>
    internal sealed record WhileNode(SourceSpan Source, CSharpSyntax<ExpressionSyntax> Condition, Block Body) : Node(Source)
    {
        /// <summary>
        /// Parses a while loop after its introducing token has been consumed.
        /// </summary>
        public static WhileNode Parse(Parser parser, WhileToken token) => new
        (
            token.SourceSpan,
            token.Expression,
            parser.ParseRequiredBody(token)
        );
    }

    /// <summary>
    /// Represents the special mixin caller-block output statement.
    /// </summary>
    internal sealed record MixinBlockNode(SourceSpan Source) : Node(Source)
    {
        /// <summary>
        /// Parses a mixin caller-block output statement.
        /// </summary>
        public static MixinBlockNode Parse(MixinBlockToken token) => new(token.SourceSpan);
    }
}
