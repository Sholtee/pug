/********************************************************************************
* Nodes.Statements.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Represents a document type declaration.
    /// </summary>
    internal sealed record DoctypeNode(SourceSpan Source, string Value) : Node(Source)
    {
        /// <summary>
        /// Parses a document type declaration.
        /// </summary>
        public static DoctypeNode Parse(DoctypeToken token) => new(SourceSpan.From(token), token.Value);
    }

    /// <summary>
    /// Represents a rendered or silent PUG comment.
    /// </summary>
    internal sealed record CommentNode(SourceSpan Source, string Value, bool IsRendered) : Node(Source)
    {
        /// <summary>
        /// Parses a rendered comment.
        /// </summary>
        public static CommentNode Parse(RenderedCommentToken token) => new(SourceSpan.From(token), token.Value, true);

        /// <summary>
        /// Parses a silent comment.
        /// </summary>
        public static CommentNode Parse(SilentCommentToken token) => new(SourceSpan.From(token), token.Value, false);
    }

    /// <summary>
    /// Represents unbuffered C# statements.
    /// </summary>
    internal sealed record CodeNode(SourceSpan Source, SyntaxList<StatementSyntax> Statements) : Node(Source)
    {
        /// <summary>
        /// Parses an unbuffered code token.
        /// </summary>
        public static CodeNode Parse(UnbufferedCodeToken token) => new(SourceSpan.From(token), token.Statements);
    }

    /// <summary>
    /// Represents a PUG while loop.
    /// </summary>
    internal sealed record WhileNode(SourceSpan Source, ExpressionSyntax Condition, Block Body) : Node(Source)
    {
        /// <summary>
        /// Parses a while loop after its introducing token has been consumed.
        /// </summary>
        public static WhileNode Parse(Parser parser, WhileToken token) => new
        (
            SourceSpan.From(token),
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
        public static MixinBlockNode Parse(MixinBlockToken token) => new(SourceSpan.From(token));
    }
}
