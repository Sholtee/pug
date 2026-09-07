/********************************************************************************
* SourceMappingExtensions.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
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

        private static string EscapeDirectivePath(string path)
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

        extension(ExpressionSyntax expression)
        {
            /// <summary>
            /// Surrounds the expression with directives that map it to its original source span.
            /// </summary>
            public ExpressionSyntax WithSourceMapping(SourceSpan span)
            {
                string path = EscapeDirectivePath(span.Document?.Name ?? "<anonymous>");

                // Start at column zero and preserve the original interior trivia,
                // including indentation on subsequent source lines.
                return expression
                    .WithLeadingTrivia
                    (
                        expression.GetLeadingTrivia().Insert(0, LineFeed).Add(LineFeed).Add
                        (
                            Trivia
                            (
                                LineSpanDirectiveTrivia
                                (
                                    LineDirectivePosition(Literal(span.Start.Line), Literal(span.Start.Column)),
                                    LineDirectivePosition(Literal(span.End.Line), Literal(span.End.Column)),
                                    // #line filenames do not interpret C# escapes. Literal(path) would
                                    // double backslashes when the generated source is serialized.
                                    Literal($"\"{path}\"", path),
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
                    )
                    .WithTrailingTrivia
                    (
                        s_sourceMappingEndTrivia
                            .AddRange(expression.GetTrailingTrivia())
                            .Add(LineFeed)
                    );
            }
        }

        extension(CompilationUnitSyntax unit)
        {
            /// <summary>
            /// Hides generated code that is outside an explicitly mapped source span.
            /// </summary>
            public CompilationUnitSyntax WithHiddenSourceMapping() => unit.WithLeadingTrivia
            (
                TriviaList(s_hiddenLineDirective).AddRange(unit.GetLeadingTrivia())
            );
        }
    }
}
