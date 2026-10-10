/********************************************************************************
* Tokens.UnbufferedCode.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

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

        private static bool TryParseStatements(
            LexerState state,
            string value,
            int valueStart,
            int tokenEnd,
            [NotNullWhen(true)] out List<CSharpSyntax<StatementSyntax>>? statements)
        {
            const string
                c_blockPrefix = "{\n",
                c_blockSuffix = "\n}";

            statements = null;
            SourceReader source = state.Source;

            BlockSyntax body = (BlockSyntax) SyntaxFactory.ParseStatement
            (
                string.Concat(c_blockPrefix, value, c_blockSuffix),
                offset: 0,
                options: state.ParseOptions,
                consumeFullText: true
            );

            Diagnostic? error = body
                .GetDiagnostics()
                .FirstOrDefault(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error);

            if (error is not null)
            {
                // The parsed value preserves the source character-for-character. Subtract
                // only the wrapper prefix and clamp parser-only suffix diagnostics to the
                // real token boundary.
                int errorOffset = Math.Min
                (
                    valueStart + Math.Max(error.Location.SourceSpan.Start - c_blockPrefix.Length, 0),
                    tokenEnd
                );

                state.Diagnostics.AddLexerError(Resources.UnbufferedCodeToken_InvalidCode, source.GetLocation(errorOffset), source.Document);
                return false;
            }

            statements =
            [
                ..body.Statements.Select
                (
                    statement => new CSharpSyntax<StatementSyntax>
                    (
                        statement,
                        new SourceSpan
                        (
                            source.Document,
                            source.GetLocation(valueStart + statement.SpanStart - c_blockPrefix.Length),
                            source.GetLocation(Math.Min(valueStart + statement.Span.End - c_blockPrefix.Length, tokenEnd))
                        )
                    )
                )
            ];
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
                    relativeValueEnd = value.AsSpan(valueStart).IndexOfAny(c_lineBreakCharacters),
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

            // Preserve indentation and line endings so Roslyn's character offsets
            // map directly back to the consumed source.
            string value = source.Read(valueStart, tokenEnd - valueStart).ToString();

            // A PUG line terminates inline unbuffered code. Put the synthetic
            // terminator on its own line so a trailing C# comment cannot consume it.
            if (!isBlock)
                value = string.Concat(value, "\n;");

            if (!TryParseStatements
            (
                state,
                value,
                valueStart,
                tokenEnd,
                out List<CSharpSyntax<StatementSyntax>>? statements
            ))
                return TokenizationResult.Error;

            // Remove only the parser-only empty statement left when inline code
            // already supplied its terminator.
            if (!isBlock && statements[^1].Syntax is EmptyStatementSyntax)
                statements.RemoveAt(statements.Count - 1);

            // Comment-only inline input becomes empty after removing the synthetic
            // terminator. Report empty inline input at its start and blocks at their end.
            if (statements.Count is 0)
            {
                state.Diagnostics.AddLexerError
                (
                    Resources.UnbufferedCodeToken_InvalidCode,
                    source.GetLocation(isBlock ? tokenEnd : valueStart),
                    source.Document
                );
                return TokenizationResult.Error;
            }

            token = new UnbufferedCodeToken
            {
                Statements = statements,
                SourceSpan = new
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
