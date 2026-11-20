/********************************************************************************
* SourceMappingExtensions.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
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

    internal static class SourceMappingExtensions
    {
        #region Private
        private static readonly SyntaxAnnotation s_operandAnnotation = new();

        private static readonly SyntaxTrivia s_hiddenLineDirective = CreateLineDirective(SyntaxKind.HiddenKeyword);

        private static readonly SyntaxTriviaList s_sourceMappingEndTrivia = TriviaList
        (
            LineFeed,
            CreateLineDirective(SyntaxKind.DefaultKeyword),
            s_hiddenLineDirective
        );

        private static SyntaxTrivia CreateLineDirective(SyntaxKind value) => Trivia
        (
            LineDirectiveTrivia
            (
                Token(value),
                isActive: true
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
            )
        );
        #endregion

        /// <summary>
        /// Surrounds the syntax with directives that map it to its original source span.
        /// </summary>
        /// <remarks>A wrapper must embed the supplied operand once, with its prefix on the same line.</remarks>
        public static TSyntax WithSourceMapping<TSyntax>(this TSyntax syntax, SourceSpan span, Func<TSyntax, TSyntax>? wrap = null) where TSyntax : CSharpSyntaxNode
        {
            string path = span.Document?.Name ?? "<anonymous>";

            // Save the original leading trivia so it can be restored before the opening #line
            // directive, even if the operand is wrapped in generated code.
            SyntaxTriviaList leading = syntax.GetLeadingTrivia();

            // Start the closing directives on a new line. #line default ends the template mapping,
            // and #line hidden marks the generated code that follows as hidden. Preserve the
            // original trailing trivia after the directives and put the next token on a new line.
            syntax = syntax.WithTrailingTrivia
            (
                s_sourceMappingEndTrivia
                    .AddRange(syntax.GetTrailingTrivia())
                    .Add(LineFeed)
            );

            // A diagnostic on the generated prefix belongs to the whole operand. Keep the end
            // directive on the operand so tokens in the generated suffix stay hidden.
            int characterOffset = 0;
            if (wrap is not null)
            {
                syntax = wrap
                (
                    syntax
                        .WithoutLeadingTrivia()
                        .WithAdditionalAnnotations(s_operandAnnotation)
                );

                // The operand precedes any marked descendants in Roslyn's traversal.
                SyntaxNode operand = syntax
                    .GetAnnotatedNodes(s_operandAnnotation)
                    .First();

                characterOffset = operand.SpanStart - syntax.SpanStart;
            }

            // Start at column zero and preserve the original interior trivia,
            // including indentation on subsequent source lines.
            return syntax.WithLeadingTrivia
            (
                leading.Insert(0, LineFeed).Add(LineFeed).Add
                (
                    Trivia
                    (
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
                            characterOffset is 0 ? default : Literal(characterOffset),
                            // The tree keeps the logical name. Only the serialized filename needs
                            // escaping, and #line treats backslashes literally.
                            Literal($"\"{EscapeDirectivePath(path)}\"", path),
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
                        )
                    )
                )
            );

            // In a #line directive, a quote ends the filename and a line break ends the directive.
            // Percent-encode those characters and '%' itself so a name containing the text "%22"
            // stays distinct from one containing a quote.
            static string EscapeDirectivePath(string path)
            {
                StringBuilder? escaped = null;

                for (int index = 0; index < path.Length; index++)
                {
                    string? replacement = path[index] switch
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

                    // Skip unchanged characters until the first escape creates the builder
                    // and copies the unchanged prefix.
                    if (replacement is null)
                        escaped?.Append(path[index]);
                    else
                    {
                        escaped ??= new StringBuilder(path.Length).Append(path, 0, index);
                        escaped.Append(replacement);
                    }
                }

                return escaped?.ToString() ?? path;
            }
        }

        /// <summary>
        /// Hides generated code that is outside an explicitly mapped source span.
        /// </summary>
        public static CompilationUnitSyntax WithHiddenSourceMapping(this CompilationUnitSyntax unit) => unit.WithLeadingTrivia
        (
            TriviaList(s_hiddenLineDirective).AddRange(unit.GetLeadingTrivia())
        );
    }
}