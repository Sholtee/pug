/********************************************************************************
* Nodes.Statements.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a document type declaration.
    /// </summary>
    internal sealed record PugDoctypeNode(PugSourceSpan Source, string Value) : PugNode(Source)
    {
        /// <summary>
        /// Parses a document type declaration.
        /// </summary>
        public static PugDoctypeNode Parse(DoctypeToken token) => new(PugSourceSpan.From(token), token.Value);
    }

    /// <summary>
    /// Represents a rendered or silent PUG comment.
    /// </summary>
    internal sealed record PugCommentNode(PugSourceSpan Source, string Value, bool IsRendered) : PugNode(Source)
    {
        /// <summary>
        /// Parses a rendered comment.
        /// </summary>
        public static PugCommentNode Parse(RenderedCommentToken token) => new(PugSourceSpan.From(token), token.Value, true);

        /// <summary>
        /// Parses a silent comment.
        /// </summary>
        public static PugCommentNode Parse(SilentCommentToken token) => new(PugSourceSpan.From(token), token.Value, false);
    }

    /// <summary>
    /// Represents unbuffered C# statements.
    /// </summary>
    internal sealed record PugCodeNode(PugSourceSpan Source, SyntaxList<StatementSyntax> Statements) : PugNode(Source)
    {
        /// <summary>
        /// Parses an unbuffered code token.
        /// </summary>
        public static PugCodeNode Parse(UnbufferedCodeToken token) => new(PugSourceSpan.From(token), token.Statements);
    }

    /// <summary>
    /// Represents a PUG while loop.
    /// </summary>
    internal sealed record PugWhileNode(PugSourceSpan Source, ExpressionSyntax Condition, PugBlock Body) : PugNode(Source)
    {
        /// <summary>
        /// Parses a while loop after its introducing token has been consumed.
        /// </summary>
        public static PugWhileNode Parse(PugParser parser, WhileToken token) => new
        (
            PugSourceSpan.From(token),
            token.Expression,
            parser.ParseRequiredBody(token)
        );
    }

    /// <summary>
    /// Represents the special mixin caller-block output statement.
    /// </summary>
    internal sealed record PugMixinBlockNode(PugSourceSpan Source) : PugNode(Source)
    {
        /// <summary>
        /// Parses a mixin caller-block output statement.
        /// </summary>
        public static PugMixinBlockNode Parse(MixinBlockToken token) => new(PugSourceSpan.From(token));
    }
}
