/********************************************************************************
* SourceMappingExtensions.cs                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Linq;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer
{
    using Lexer;
    using Parser;

    /// <summary>
    /// Extends <see cref="CodeNode"/> and <see cref="CSharpSyntaxNode"/> to map generated C# to template source.
    /// </summary>
    internal static class SourceMappingExtensions
    {
        #region Private
        private static readonly SyntaxAnnotation s_operandAnnotation = new();

        private static readonly SyntaxTriviaList
            s_hiddenLineDirective = ParseLeadingTrivia("#line hidden\n"),
            s_restoreWarnings = ParseLeadingTrivia("\n#pragma warning restore\n"),
            s_sourceMappingEndTrivia = ParseLeadingTrivia("\n#line default\n").AddRange(s_hiddenLineDirective),
            s_disableWarnings = ParseLeadingTrivia("\n#pragma warning disable\n");

        /// <summary>
        /// Creates a line directive for the original template span, including its logical document name.
        /// </summary>
        /// <example>
        /// For <c>p= Title</c> on line 1 of <c>100%.pug</c>, the syntax tree keeps the original
        /// filename, while the generated C# escapes the percent sign.
        /// <code>
        /// #line (1, 4) - (1, 9) "100%25.pug"
        /// </code>
        /// </example>
        private static LineSpanDirectiveTriviaSyntax CreateLineDirective(SourceSpan span)
        {
            string path = span.Document?.Name ?? "<anonymous>";
            return
                LineSpanDirectiveTrivia
                (
                    LineDirectivePosition
                    (
                        Literal(span.Start.Line),
                        Literal(span.Start.Column)
                    ),
                    LineDirectivePosition
                    (
                        Literal(span.End.Line),
                        Literal(span.End.Column)
                    ),
                    default,
                    // The tree keeps the logical name. Only the serialized filename needs escaping.
                    Literal(EscapeDirectivePath(path), path),
                    true
                )
                .NormalizeWhitespace(eol: "\n")
                .WithEndOfDirectiveToken
                (
                    Token
                    (
                        TriviaList(),
                        SyntaxKind.EndOfDirectiveToken,
                        TriviaList(LineFeed)
                    )
                );

            // In a #line directive, a quote ends the filename and a line break ends the directive.
            // Percent-encode those characters and '%' itself so a name containing the text "%22"
            // stays distinct from one containing a quote.
            static string EscapeDirectivePath(string path)
            {
                StringBuilder escaped = new StringBuilder(path.Length + 2).Append('"');

                foreach (char character in path)
                {
                    string? replacement = character switch
                    {
                        '%' => "%25",
                        '"' => "%22",
                        '\r' => "%0D",
                        '\n' => "%0A",
                        '\u0085' => "%C2%85",
                        '\u2028' => "%E2%80%A8",
                        '\u2029' => "%E2%80%A9",
                        _ => null
                    };

                    if (replacement is null)
                        escaped.Append(character);
                    else
                        escaped.Append(replacement);
                }

                return escaped.Append('"').ToString();
            }
        }
        #endregion

        /// <summary>
        /// Maps an indented C# block as one fragment so authored directives span statements.
        /// </summary>
        /// <example>
        /// For a block beginning with <c>-</c> on line 1 of <c>Page.pug</c>, the first statement
        /// opens the mapping and the last closes it. The blank line after <c>#line</c> represents
        /// the line with the dash. The template's pragma applies to both declarations.
        /// <code>
        /// #pragma warning restore
        /// #line (1, 1) - (4, 13) "Page.pug"
        ///
        ///   #pragma warning disable CS0219
        ///   int x = 1;
        ///   int y = 2;
        ///
        /// #line default
        /// #line hidden
        ///
        /// #pragma warning disable
        /// </code>
        /// </example>
        public static StatementSyntax GetMappedStatement(this CodeNode block, int index)
        {
            StatementSyntax statement = block.Statements[index].Syntax;

            // The first statement retains the newline after "-" and the original indentation.
            if (index is 0)
                statement = statement.WithLeadingTrivia
                (
                    s_restoreWarnings
                        .Add
                        (
                            Trivia
                            (
                                CreateLineDirective(block.Source)
                            )
                        )
                        .AddRange
                        (
                            statement.GetLeadingTrivia()
                        )
                );

            if (index == block.Statements.Count - 1)
                statement = statement.WithTrailingTrivia
                (
                    statement
                        .GetTrailingTrivia()
                        .AddRange(s_sourceMappingEndTrivia)
                        .AddRange(s_disableWarnings)
                );

            return statement;
        }

        /// <summary>
        /// Maps a C# fragment to its template span and restores compiler warnings for the fragment.
        /// </summary>
        /// <remarks>
        /// When supplied, <paramref name="wrap"/> must embed the operand once after a single-line prefix.
        /// The prefix has its own mapping so conversion errors point to the template while warnings
        /// stay disabled on the generated code.
        /// </remarks>
        /// <example>
        /// For <c>if ready</c>, only the condition needs a mapping. The first character of
        /// <c>ready</c> maps to column 4, even though it starts at column 1 in the generated C#.
        /// <code>
        /// if (
        /// #pragma warning restore
        ///
        /// #line (1, 4) - (1, 9) "Page.pug"
        /// ready
        /// #line default
        /// #line hidden
        ///
        /// #pragma warning disable
        /// )
        /// </code>
        /// For <c>p= 1 + missing</c>, the first <c>#line</c> maps the generated cast. The second
        /// <c>#line</c> preserves token positions, so Roslyn reports <c>missing</c> at column 8.
        /// <code>
        /// #line (1, 4) - (1, 15) 10 "Page.pug"
        /// (object?)(
        /// #pragma warning restore
        ///
        /// #line (1, 4) - (1, 15) "Page.pug"
        /// 1 + missing
        /// #line default
        /// #line hidden
        ///
        /// #pragma warning disable
        /// )
        /// </code>
        /// For <c>p= System.GC.Collect()</c>, the call returns <c>void</c>. Roslyn flags the
        /// generated cast with <c>CS0030</c>. The first mapping points that error to the call
        /// starting at column 4.
        /// </example>
        public static TSyntax WithSourceMapping<TSyntax>(this TSyntax syntax, SourceSpan span, Func<TSyntax, TSyntax>? wrap = null, SourceLocation? leadingTriviaStart = null) where TSyntax : CSharpSyntaxNode
        {
            LineSpanDirectiveTriviaSyntax line = CreateLineDirective(span);

            // Restore warnings before any template pragma so the author can still disable a warning.
            SyntaxTriviaList leading = s_restoreWarnings;
            if (leadingTriviaStart is { } start)
                // A #warning can precede the first token, where the operand's mapping begins.
                leading = leading.Add
                (
                    Trivia
                    (
                        CreateLineDirective
                        (
                            new SourceSpan(span.Document, start, span.Start)
                        )
                    )
                );

            // Attach the closing directives to the operand so they precede the wrapper's final ')'.
            syntax = syntax
                .WithLeadingTrivia
                (
                    leading
                        .AddRange
                        (
                            syntax.GetLeadingTrivia()
                        )
                        .Add(LineFeed)
                        .Add
                        (
                            Trivia(line)
                        )
                )
                .WithTrailingTrivia
                (
                    s_sourceMappingEndTrivia
                        .AddRange
                        (
                            syntax.GetTrailingTrivia()
                        )
                        .AddRange(s_disableWarnings)
                );

            if (wrap is null)
                return syntax;

            // Mark the operand before wrapping it. In (value)(value), only the second "value"
            // is the operand, even though the generated type has the same spelling.
            TSyntax wrapped = wrap
            (
                syntax.WithAdditionalAnnotations(s_operandAnnotation)
            );

            // The operand's FullSpan starts before its leading directives. For "unless ready",
            // subtracting the wrapper's start leaves just "!(" (2 characters). The operand's
            // SpanStart would count the #pragma and #line text as part of the prefix.
            SyntaxToken offset =
                Literal
                (
                    wrapped
                        .GetAnnotatedNodes(s_operandAnnotation)
                        .First()
                        .FullSpan
                        .Start - wrapped.SpanStart
                )
                .WithTrailingTrivia(Space);

            return wrapped.WithLeadingTrivia
            (
                LineFeed,
                Trivia
                (
                    // The 10 in '#line (1, 4) - (1, 15) 10 "Page.pug"' is the length of "(object?)(".
                    // Roslyn maps errors starting within those 10 characters to the declared span.
                    // Only this copy has an offset. The operand keeps its own column mapping.
                    line.WithCharacterOffset(offset)
                )
            );
        }

        /// <summary>
        /// Hides generated code that is outside an explicitly mapped source span.
        /// </summary>
        /// <example>
        /// At the start of a renderer, <c>#line hidden</c> hides the generated setup from the
        /// debugger. The existing directives control warnings and nullable analysis separately.
        /// <code>
        /// #line hidden
        /// #pragma warning disable
        /// #nullable restore
        /// </code>
        /// </example>
        public static CompilationUnitSyntax WithHiddenSourceMapping(this CompilationUnitSyntax unit) => unit.WithLeadingTrivia
        (
            s_hiddenLineDirective.AddRange
            (
                unit.GetLeadingTrivia()
            )
        );
    }
}