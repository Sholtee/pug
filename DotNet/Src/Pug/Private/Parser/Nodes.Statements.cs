/********************************************************************************
* Nodes.Statements.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Globalization;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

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
        private sealed class State(DoctypeToken token)
        {
            public DoctypeToken? Pending { get; set; } = token;

            public DocType Type { get; } = DocType.Parse(token.Value);
        }

        /// <summary>
        /// Makes the layout's declared type available to mixins that precede its declaration.
        /// </summary>
        public static void Initialize(Parser parser, DoctypeToken? declared)
        {
            if (declared is not null)
                parser.AddState
                (
                    new State(declared)
                );
        }

        /// <summary>
        /// Gets the type selected by composition, even after its token has been consumed.
        /// </summary>
        public static DocType? GetDeclaredType(Parser parser) => parser.TryGetState(out State? state) ? state.Type : null;

        /// <summary>
        /// Accepts the exact declaration selected by composition once.
        /// </summary>
        public static DoctypeNode Parse(Parser parser, DoctypeToken token)
        {
            if (!parser.TryGetState(out State? state) || !ReferenceEquals(token, state.Pending))
                parser.Unexpected(token);

            state.Pending = null;
            return new DoctypeNode(token.SourceSpan, state.Type);
        }
    }

    /// <summary>
    /// Represents a rendered or silent Pug comment.
    /// </summary>
    internal sealed record CommentNode(SourceSpan Source, string Value, bool IsRendered) : Node(Source)
    {
        #region Private
        // A comment in a leading mixin can precede the html root that makes "--" valid.
        private sealed class State : IParserCompletion
        {
            public List<CommentNode> Rendered { get; } = [];

            public void Complete(DocumentMode mode, DiagnosticBag diagnostics)
            {
                bool html = mode is DocumentMode.Html;

                foreach (CommentNode comment in Rendered)
                    comment.Validate(html, diagnostics);
            }
        }

        /// <summary>
        /// Reports comment text that cannot be represented in the effective document mode.
        /// </summary>
        private void Validate(bool html, DiagnosticBag diagnostics)
        {
            // Pug source             HTML       XML and non-terse
            //   // menu - desktop    valid      valid
            //   // menu -- desktop   valid      invalid
            //   // menu -            valid      invalid
            //   //> menu             invalid    valid
            //   // menu --> end      invalid    invalid
            //
            // In HTML, "//> menu" would produce "<!--> menu-->", closing the comment immediately.
            // The lexer treats "//-> menu" as silent, so a rendered comment cannot start with "->".
            bool invalid = html
                ? Value.StartsWith(">", StringComparison.Ordinal) ||
                    Value.Contains("<!--") ||
                    Value.Contains("-->") ||
                    Value.Contains("--!>") ||
                    Value.EndsWith("<!-", StringComparison.Ordinal)
                : Value.Contains("--") || Value.EndsWith("-", StringComparison.Ordinal);

            if (invalid)
                diagnostics.AddParserError
                (
                    DiagnosticCode.InvalidComment,
                    html ? Resources.Parser_InvalidHtmlComment : Resources.Parser_InvalidXmlComment,
                    Source.Start,
                    Source.Document
                );
        }
        #endregion

        /// <summary>
        /// Parses a comment and defers validation of rendered text until the document mode is known.
        /// </summary>
        public static CommentNode Parse(Parser parser, CommentToken token)
        {
            CommentNode node = new(token.SourceSpan, token.Value, token.IsRendered);

            if (node.IsRendered)
                parser
                    .GetOrCreateState<State>()
                    .Rendered
                    .Add(node);

            return node;
        }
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

                parser.Diagnostics.AddParserError
                (
                    DiagnosticCode.EscapingJump,
                    keyword.IsKind(SyntaxKind.GotoKeyword)
                        ? Resources.Parser_GotoNotAllowed
                        : string.Format(CultureInfo.InvariantCulture, Resources.Parser_EscapingJump, keyword.Text),
                    source.Start.Advance
                    (
                        // The statement span and ToString() both start after leading trivia.
                        statement
                            .Syntax
                            .ToString()
                            .AsSpan(0, keyword.SpanStart - statement.Syntax.SpanStart)
                    ),
                    source.Document
                );
            }

            return new CodeNode(token.SourceSpan, token.Statements);
        }
    }

    /// <summary>
    /// Represents a Pug while loop.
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
        public static MixinBlockNode Parse(Parser parser, MixinBlockToken token)
        {
            if (!parser.TryGetState(out MixinState? state) || state.Depth == 0)
                parser.Unexpected(token);

            return new MixinBlockNode(token.SourceSpan);
        }
    }
}
