/********************************************************************************
* CSharpSyntax.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    /// <summary>
    /// Provides predefined and synthesized C# syntax values.
    /// </summary>
    internal static class CSharpSyntax
    {
        /// <summary>
        /// Gets a value representing the absence of an expression.
        /// </summary>
        public static CSharpSyntax<ExpressionSyntax> Empty { get; } = new
        (
            SyntaxFactory.IdentifierName(SyntaxFactory.MissingToken(SyntaxKind.IdentifierToken)),
            null
        );

        /// <summary>
        /// Creates a string literal with no C# source span for template-authored text.
        /// </summary>
        public static CSharpSyntax<ExpressionSyntax> FromStringLiteral(string value) => new
        (
            SyntaxFactory.LiteralExpression
            (
                SyntaxKind.StringLiteralExpression,
                SyntaxFactory.Literal(value)
            ),
            null
        );
    }

    /// <summary>
    /// Couples C# syntax with the original Pug source span it represents.
    /// </summary>
    internal sealed record CSharpSyntax<TSyntax>(TSyntax Syntax, SourceSpan? SourceSpan) where TSyntax : CSharpSyntaxNode
    {
        private static SourceSpan GetSourceSpan(SourceReader source, int syntaxStart, TSyntax syntax) => new
        (
            source.Document,
            source.GetLocation(syntaxStart + syntax.SpanStart),
            source.GetLocation(syntaxStart + syntax.Span.End)
        );

        private static TSyntax WithoutLeadingWhitespaceTrivia(TSyntax syntax)
        {
            SyntaxTriviaList leadingTrivia = syntax.GetLeadingTrivia();
            while (leadingTrivia.Count > 0 && leadingTrivia[0].IsKind(SyntaxKind.WhitespaceTrivia))
                leadingTrivia = leadingTrivia.RemoveAt(0);

            return syntax.WithLeadingTrivia(leadingTrivia);
        }

        private static TSyntax WithoutTrailingWhitespaceTrivia(TSyntax syntax)
        {
            SyntaxTriviaList trailingTrivia = syntax.GetTrailingTrivia();
            while (trailingTrivia.Count > 0 && trailingTrivia[^1].IsKind(SyntaxKind.WhitespaceTrivia))
                trailingTrivia = trailingTrivia.RemoveAt(trailingTrivia.Count - 1);

            return syntax.WithTrailingTrivia(trailingTrivia);
        }

        /// <summary>
        /// Creates source-backed syntax and calculates its span from the parser-relative position.
        /// </summary>
        public CSharpSyntax(SourceReader source, int syntaxStart, TSyntax syntax) : this
        (
            syntax,
            GetSourceSpan(source, syntaxStart, syntax)
        )
        {
            // SourceSpan starts at the first token, after any leading #warning. Map the leading
            // trivia from FullSpan.Start so Roslyn counts blank lines and indentation before the directive.
            if (syntax.ContainsDirectives && syntax.GetFirstDirective()?.SpanStart < syntax.SpanStart)
                LeadingTriviaStart = source.GetLocation(syntaxStart + syntax.FullSpan.Start);
        }

        /// <summary>
        /// The template position of leading trivia when it contains directives before the first token.
        /// </summary>
        public SourceLocation? LeadingTriviaStart { get; private init; }

        /// <summary>
        /// Removes outer whitespace trivia while preserving comments and the original source span.
        /// </summary>
        public CSharpSyntax<TSyntax> WithoutOuterWhitespaceTrivia()
        {
            TSyntax trimmed = WithoutLeadingWhitespaceTrivia(Syntax);
            return this with
            {
                Syntax = WithoutTrailingWhitespaceTrivia(trimmed),

                // Trimming spaces and tabs leaves the line unchanged. Advance the source column
                // by the width removed from the front, before trailing whitespace is trimmed.
                LeadingTriviaStart = LeadingTriviaStart is { } start
                    ? new SourceLocation(start.Line, start.Column + Syntax.FullSpan.Length - trimmed.FullSpan.Length)
                    : null
            };
        }

        /// <summary>
        /// Returns the full text represented by the wrapped syntax.
        /// </summary>
        public string ToFullString() => Syntax.ToFullString();

        /// <inheritdoc/>
        public override string ToString() => Syntax.ToString();
    }
}
