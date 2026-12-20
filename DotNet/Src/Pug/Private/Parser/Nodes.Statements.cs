/********************************************************************************
* Nodes.Statements.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Globalization;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Pug.Parser
{
    using CodeAnalysis;
    using Lexer;
    using Properties;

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
        public static CommentNode Parse(CommentToken token) => new(token.SourceSpan, token.Value, token.IsRendered);
    }

    /// <summary>
    /// Represents unbuffered C# statements.
    /// </summary>
    internal sealed record CodeNode(SourceSpan Source, IReadOnlyList<CSharpSyntax<StatementSyntax>> Statements) : Node(Source)
    {
        /// <summary>
        /// Parses an unbuffered code token.
        /// </summary>
        public static CodeNode Parse(Parser parser, UnbufferedCodeToken token)
        {
            foreach (CSharpSyntax<StatementSyntax> statement in token.Statements)
            {
                if (!statement.Syntax.TryFindEscapingJump(out SyntaxToken keyword))
                    continue;

                SourceSpan source = statement.SourceSpan!.Value;
                FileLinePositionSpan span = statement.Syntax.SyntaxTree.GetLineSpan
                (
                    TextSpan.FromBounds(statement.Syntax.SpanStart, keyword.SpanStart)
                );
                int lines = span.EndLinePosition.Line - span.StartLinePosition.Line;

                // Only the first line starts at the statement's column. Later lines retain their template indentation.
                parser.Diagnostics.AddParserError
                (
                    DiagnosticCode.EscapingJump,
                    string.Format(CultureInfo.InvariantCulture, Resources.Parser_EscapingJump, keyword.Text),
                    new SourceLocation
                    (
                        source.Start.Line + lines,
                        lines is 0
                            ? source.Start.Column + span.EndLinePosition.Character - span.StartLinePosition.Character
                            : span.EndLinePosition.Character + 1
                    ),
                    source.Document
                );
            }

            return new CodeNode(token.SourceSpan, token.Statements);
        }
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
