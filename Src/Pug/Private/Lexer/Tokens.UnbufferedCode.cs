/********************************************************************************
* Tokens.UnbufferedCode.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    using Exceptions;
    using Properties;

    /// <summary>
    /// Represents an unbuffered C# code token.
    /// </summary>
    /// <example><code><![CDATA[- var title = "Pug"]]></code></example>
    internal sealed record UnbufferedCodeToken : Token
    {
        #region Private
        private const string c_nestedIndentation = "  ";

        private static List<CSharpSyntax<StatementSyntax>> ParseStatements(LexerState state, string value, int valueStart, int tokenEnd)
        {
            const string
                c_blockPrefix = "{\n",
                c_blockSuffix = "\n}";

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

                throw new SourceException(Resources.UnbufferedCodeToken_InvalidCode, source.GetLocation(errorOffset), source.Document);
            }

            return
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
        }

        private static void WriteNested(ITextOutput output, string value)
        {
            for (int valueStart = 0; valueStart < value.Length;)
            {
                int
                    relativeValueEnd = value.AsSpan(valueStart).IndexOfAny("\r\n"),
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

        public static bool TryTokenize(LexerState state, out UnbufferedCodeToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not '-')
                return false;

            SourceLocation start = source.Location;
            int valueStart = source.Skip(1, c_inlineWhitespaceCharacters) + 1;

            token = source.IsEndOfLine(valueStart) ? TryTokenizeBlock() : TryTokenizeStatement();

            return true;

            UnbufferedCodeToken TryTokenizeStatement()
            {
                ReadOnlySpan<char> value = source.ReadUntil(valueStart, c_lineBreakCharacters);
                int tokenEnd = valueStart + value.Length;

                List<CSharpSyntax<StatementSyntax>> statements = ParseStatements
                (
                    state,
                    // A PUG line terminates inline unbuffered code, so make that delimiter
                    // explicit only in Roslyn's input. Put it on its own line so a trailing
                    // C# line comment cannot consume it. The consumed source remains unchanged.
                    string.Concat(value.ToString(), "\n;"),
                    valueStart,
                    tokenEnd
                );

                // When the user already supplied the terminator, the parser-only one becomes
                // a final empty statement. Remove only that artifact and retain every
                // statement originating from the source.
                if (statements[^1].Syntax is EmptyStatementSyntax)
                    statements.RemoveAt(statements.Count - 1);

                // For comment-only input, the parser-only terminator is the sole statement.
                // Removing it must not turn the token into an apparently valid empty list.
                if (statements.Count is 0)
                    throw new SourceException(Resources.UnbufferedCodeToken_InvalidCode, source.GetLocation(valueStart), source.Document);

                return new UnbufferedCodeToken
                {
                    Statements = statements,
                    SourceSpan = new
                    (
                        source.Document,
                        start,
                        source.Consume(tokenEnd)
                    )
                };
            }

            UnbufferedCodeToken TryTokenizeBlock()
            {
                int tokenEnd = valueStart;

                while (LineIndentation.TryRead(state, tokenEnd, out LineIndentation lineIndentation))
                {
                    if (!source.IsEndOfLine(tokenEnd + lineIndentation.PrefixLength))
                    {
                        if (lineIndentation.Indents <= state.Indentation.CurrentIndent)
                            break;
                    }

                    int contentStart = tokenEnd + lineIndentation.PrefixLength;

                    tokenEnd = contentStart + source.ReadUntil(contentStart, c_lineBreakCharacters).Length;
                }

                List<CSharpSyntax<StatementSyntax>> statements = ParseStatements
                (
                    state,
                    // Preserve indentation and line endings so Roslyn's character offsets
                    // map directly back to the consumed source.
                    source.Read(valueStart, tokenEnd - valueStart).ToString(),
                    valueStart,
                    tokenEnd
                );

                if (statements.Count is 0)
                    throw new SourceException(Resources.UnbufferedCodeToken_InvalidCode, source.GetLocation(tokenEnd), source.Document);

                return new UnbufferedCodeToken
                {
                    Statements = statements,
                    SourceSpan = new
                    (
                        source.Document,
                        start,
                        source.Consume(tokenEnd)
                    )
                };
            }
        }

        /// <summary>
        /// Gets the parsed C# statements together with their original source spans.
        /// </summary>
        public required IReadOnlyList<CSharpSyntax<StatementSyntax>> Statements { get; init; }

        public override void WriteTo(ITextOutput output)
        {
            output.Write("-");

            for (int index = 0; index < Statements.Count; index++)
            {
                output.WriteLine();

                WriteNested
                (
                    output,
                    Statements[index]
                        .Syntax
                        .NormalizeWhitespace(indentation: c_nestedIndentation, eol: output.NewLine)
                        .ToFullString()
                );
            }
        }
    }
}
