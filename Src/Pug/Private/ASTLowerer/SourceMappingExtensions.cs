/********************************************************************************
* SourceMappingExtensions.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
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

        /// <summary>
        /// Surrounds the syntax with directives that map it to its original source span.
        /// </summary>
        public static TSyntax WithSourceMapping<TSyntax>(this TSyntax syntax, SourceSpan span) where TSyntax : CSharpSyntaxNode
        {
            string path = EscapeDirectivePath(span.Document?.Name ?? "<anonymous>");

            // Start at column zero and preserve the original interior trivia,
            // including indentation on subsequent source lines.
            return (TSyntax) syntax
                .WithLeadingTrivia
                (
                    syntax.GetLeadingTrivia().Insert(0, LineFeed).Add(LineFeed).Add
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
                        .AddRange(syntax.GetTrailingTrivia())
                        .Add(LineFeed)
                );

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

        extension(CompilationUnitSyntax unit)
        {
            /// <summary>
            /// Hides generated code that is outside an explicitly mapped source span.
            /// </summary>
            public CompilationUnitSyntax WithHiddenSourceMapping() => unit.WithLeadingTrivia
            (
                TriviaList(s_hiddenLineDirective).AddRange(unit.GetLeadingTrivia())
            );

            /// <summary>
            /// Removes horizontal whitespace trivia immediately before a line break.
            /// </summary>
            public CompilationUnitSyntax WithoutTrailingWhitespace()
            {
                List<SyntaxTrivia>? removals = null;
                SyntaxTrivia previous = default;

                foreach (SyntaxToken token in unit.DescendantTokens())
                {
                    foreach (SyntaxTrivia trivia in token.LeadingTrivia)
                        VisitTrivia(trivia);

                    if (token.Span.Length > 0)
                    {
                        if (previous.IsKind(SyntaxKind.WhitespaceTrivia))
                            CheckNextCharacter(token.Text[0]);

                        previous = default;
                    }

                    foreach (SyntaxTrivia trivia in token.TrailingTrivia)
                        VisitTrivia(trivia);
                }

                return removals is null
                    ? unit
                    : unit.ReplaceTrivia(removals, static (_, _) => default);

                void VisitTrivia(SyntaxTrivia trivia)
                {
                    if (trivia.FullSpan.Length is 0)
                        return;

                    if (previous.IsKind(SyntaxKind.WhitespaceTrivia))
                        CheckNextCharacter(trivia.ToFullString()[0]);

                    previous = trivia;
                }

                void CheckNextCharacter(char character)
                {
                    if (character is '\r' or '\n')
                    {
                        removals ??= [];
                        removals.Add(previous);
                    }
                }
            }
        }
    }
}
