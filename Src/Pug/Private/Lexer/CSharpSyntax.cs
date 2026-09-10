/********************************************************************************
* CSharpSyntax.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Lexer
{
    /// <summary>
    /// Couples C# syntax with the original Pug source span it represents.
    /// </summary>
    internal readonly record struct CSharpSyntax<TSyntax>(TSyntax Syntax, SourceSpan? SourceSpan) where TSyntax : CSharpSyntaxNode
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
        }

        /// <summary>
        /// Removes outer whitespace trivia while preserving comments and the original source span.
        /// </summary>
        public CSharpSyntax<TSyntax> WithoutOuterWhitespaceTrivia() => new
        (
            WithoutTrailingWhitespaceTrivia(WithoutLeadingWhitespaceTrivia(Syntax)),
            SourceSpan
        );

        /// <summary>
        /// Replaces the syntax while preserving its original source span.
        /// </summary>
        public CSharpSyntax<TNewSyntax> WithSyntax<TNewSyntax>(TNewSyntax syntax) where TNewSyntax : CSharpSyntaxNode => new(syntax, SourceSpan);

        /// <summary>
        /// Returns the full text represented by the wrapped syntax.
        /// </summary>
        public string ToFullString() => Syntax.ToFullString();

        /// <inheritdoc/>
        public override string ToString() => Syntax.ToString();
    }
}
