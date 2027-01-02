/********************************************************************************
* Tokens.UnbufferedCode.cs                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Represents an unbuffered C# code token.
    /// </summary>
    /// <example><code><![CDATA[- var title = "Pug"]]></code></example>
    internal sealed record UnbufferedCodeToken : Token
    {
        #region Private
        private const string c_nestedIndentation = "  ";

        private static bool TryParseStatements
        (
            LexerState state,
            int valueStart,
            int tokenEnd,
            bool isBlock,
            [NotNullWhen(true)] out List<CSharpSyntax<StatementSyntax>>? statements
        )
        {
            const string c_blockPrefix = "{\n";

            statements = null;
            SourceReader source = state.Source;
            int sourceOffset = valueStart - c_blockPrefix.Length;

            // A Pug line terminates inline unbuffered code. Put the synthetic
            // terminator on its own line so a trailing C# comment cannot consume it.
            BlockSyntax body = (BlockSyntax) SyntaxFactory.ParseStatement
            (
                string.Concat
                (
                    c_blockPrefix,
                    // Preserve indentation and line endings so Roslyn's character offsets
                    // map directly back to the consumed source.
                    source.Read(valueStart, tokenEnd - valueStart).ToString(),
                    isBlock ? "\n}" : "\n;\n}"
                ),
                offset: 0,
                options: state.ParseOptions,
                consumeFullText: true
            );

            bool valid = true;
            foreach (RoslynDiagnostic diagnostic in body.GetDiagnostics())
            {
                if (diagnostic.Severity is not RoslynDiagnosticSeverity.Error)
                    continue;

                // The parsed value preserves the source character-for-character. Subtract
                // only the wrapper prefix and clamp parser-only suffix diagnostics to the
                // real token boundary.
                int errorOffset = Math.Min
                (
                    Math.Max(sourceOffset + diagnostic.Location.SourceSpan.Start, valueStart),
                    tokenEnd
                );

                state.Diagnostics.AddLexerError
                (
                    diagnostic,
                    source.GetLocation(errorOffset),
                    source.Document
                );
                valid = false;
            }

            if (!valid)
                return false;

            // Exclude only the parser-only empty statement left when inline code
            // already supplied its terminator.
            int statementCount = body.Statements.Count;
            if (!isBlock && body.Statements[^1] is EmptyStatementSyntax)
                statementCount--;

            // Comment-only inline input becomes empty after excluding the synthetic
            // terminator. Report empty inline input at its start and blocks at their end.
            if (statementCount is 0)
            {
                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.InvalidUnbufferedCode,
                    Resources.UnbufferedCodeToken_InvalidCode,
                    source.GetLocation(isBlock ? tokenEnd : valueStart),
                    source.Document
                );
                return false;
            }

            statements = new List<CSharpSyntax<StatementSyntax>>(statementCount);
            for (int index = 0; index < statementCount; index++)
            {
                StatementSyntax statement = body.Statements[index];
                SourceSpan span = new
                (
                    source.Document,
                    source.GetLocation(sourceOffset + statement.SpanStart),
                    source.GetLocation
                    (
                        Math.Min(sourceOffset + statement.Span.End, tokenEnd)
                    )
                );

                // Directives after the final statement can belong to the discarded wrapper
                // or synthetic empty statement. Keep their order and let compilation report
                // warnings and honor pragma settings, without publishing lexer warnings.
                if (index == statementCount - 1)
                {
                    SyntaxTriviaList trailing = statement.GetTrailingTrivia();

                    if (statementCount < body.Statements.Count)
                        trailing = trailing.AddRange
                        (
                            body.Statements[^1].GetLeadingTrivia()
                        );

                    statement = statement.WithTrailingTrivia
                    (
                        trailing.AddRange(body.CloseBraceToken.LeadingTrivia)
                    );
                }

                statements.Add
                (
                    new CSharpSyntax<StatementSyntax>(statement, span)
                );
            }
            return true;
        }

        private static bool TryReadBlockEnd(LexerState state, int valueStart, out int tokenEnd)
        {
            SourceReader source = state.Source;
            tokenEnd = valueStart;

            while (true)
            {
                TokenizationResult indentationResult = LineIndentation.TryRead(state, tokenEnd, out LineIndentation lineIndentation);

                if (indentationResult is TokenizationResult.Error)
                    return false;

                if (indentationResult is TokenizationResult.NoMatch)
                    return true;

                int contentStart = tokenEnd + lineIndentation.PrefixLength;

                if (!source.IsEndOfLine(contentStart) && lineIndentation.Indents <= state.Indentation.CurrentIndent)
                    return true;

                tokenEnd = contentStart + source.ReadUntil(contentStart, c_lineBreakCharacters).Length;
            }
        }

        private static void WriteNested(ITextOutput output, string value)
        {
            for (int valueStart = 0; valueStart < value.Length;)
            {
                int
                    relativeValueEnd = value
                        .AsSpan(valueStart)
                        .IndexOfAny(c_lineBreakCharacters),
                    valueEnd = relativeValueEnd < 0
                        ? value.Length
                        : valueStart + relativeValueEnd;

                if (valueEnd > valueStart)
                {
                    output.Write(c_nestedIndentation);
                    output.Write(value[valueStart..valueEnd]);
                }

                if (valueEnd == value.Length)
                    break;

                if (value[valueEnd] is '\r' && valueEnd + 1 < value.Length && value[valueEnd + 1] is '\n')
                    valueEnd++;

                output.WriteLine();
                valueStart = valueEnd + 1;
            }
        }
        #endregion

        public static TokenizationResult TryTokenize(LexerState state, out UnbufferedCodeToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not '-')
                return TokenizationResult.NoMatch;

            SourceLocation start = source.Location;
            int
                valueStart = source.Skip(1, c_inlineWhitespaceCharacters) + 1,
                tokenEnd;
            bool isBlock = source.IsEndOfLine(valueStart);

            if (isBlock)
            {
                if (!TryReadBlockEnd(state, valueStart, out tokenEnd))
                    return TokenizationResult.Error;
            }
            else
                tokenEnd = valueStart + source.ReadUntil(valueStart, c_lineBreakCharacters).Length;

            if
            (
                !TryParseStatements
                (
                    state,
                    valueStart,
                    tokenEnd,
                    isBlock,
                    out List<CSharpSyntax<StatementSyntax>>? statements
                )
            )
                return TokenizationResult.Error;

            token = new UnbufferedCodeToken
            {
                Statements = statements,
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    start,
                    source.Consume(tokenEnd)
                )
            };
            return TokenizationResult.Matched;
        }

        /// <summary>
        /// Gets the parsed C# statements together with their original source spans.
        /// </summary>
        public required IReadOnlyList<CSharpSyntax<StatementSyntax>> Statements { get; init; }

        public override void WriteTo(ITextOutput output)
        {
            output.Write("-");

            foreach (CSharpSyntax<StatementSyntax> statement in Statements)
            {
                output.WriteLine();

                WriteNested
                (
                    output,
                    statement
                        .Syntax
                        .NormalizeWhitespace(indentation: c_nestedIndentation, eol: output.NewLine)
                        .ToFullString()
                );
            }
        }
    }
}
