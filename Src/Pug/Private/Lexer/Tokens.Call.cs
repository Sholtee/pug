/********************************************************************************
* Tokens.Call.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Represents a <c>call</c> token for invoking a mixin.
    /// </summary>
    /// <example><code><![CDATA[+list(new[] { "one", "two" })]]></code></example>
    internal sealed record CallToken : ValueToken
    {
        /// <summary>
        /// Gets the comma-separated C# arguments, or <see langword="null" /> when none were provided.
        /// </summary>
        public required string? Arguments { get; init; }

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;
            const string spaces = " \t";

            if (source.Peek(0) is not '+')
                return false;

            // spaces are allowed between the + and the mixin name
            int nameStart = source.Skip(1, spaces) + 1;

            ReadOnlySpan<char> name = source.Read(nameStart, source.Skip(nameStart, NameCharacters));
            if (name.IsEmpty)
                return false;

            int tokenEnd = nameStart + name.Length;

            string? arguments = null;

            // spaces are allowed between the mixin name and (
            int argumentsStart = tokenEnd + source.Skip(tokenEnd, spaces);

            if (source.Peek(argumentsStart) is '(')
            {
                arguments = ReadArguments(source, argumentsStart, out int argumentsEnd);
                tokenEnd = argumentsEnd;
            }

            // Whitespace immediately before a line boundary belongs to the call.
            // Leaving it behind would make the line-end registration reject an
            // otherwise complete mixin invocation.
            int trailingWhitespaces = source.Skip(tokenEnd, spaces);
            if (source.IsEndOfLine(tokenEnd + trailingWhitespaces))
                tokenEnd += trailingWhitespaces;

            tokens.Add
            (
                new CallToken
                {
                    Start = source.Location,
                    Value = name.ToString(),
                    Arguments = arguments,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }

        private static string ReadArguments(SourceReader source, int start, out int tokenEnd)
        {
            string input = source.ReadUntil(start, "\r\n").ToString();

            ArgumentListSyntax arguments = SyntaxFactory.ParseArgumentList
            (
                input,
                offset: 0,
                options: CSharpParseOptions.Default,
                consumeFullText: false
            );

            SyntaxToken
                open = arguments.OpenParenToken,
                close = arguments.CloseParenToken;

            Diagnostic? diagnostic = arguments.GetDiagnostics().FirstOrDefault
            (
                diagnostic =>
                    diagnostic.Severity == DiagnosticSeverity.Error &&
                    diagnostic.Location.SourceSpan.Start < close.Span.End
            );

            if (arguments.IsMissing || open.IsMissing || close.IsMissing || diagnostic is not null)
            {
                // Roslyn reports positions relative to input. Prefer the first diagnostic; otherwise,
                // use the zero-width insertion point of the missing token (or argument list). Adding
                // start below converts that input-relative offset to an offset in the SourceReader.
                int errorOffset = diagnostic?.Location.SourceSpan.Start ??
                    (close.IsMissing
                        ? close.SpanStart
                        : open.IsMissing
                            ? open.SpanStart
                            : arguments.SpanStart);

                throw new LexerException(Resources.ValueToken_InvalidExpression, source.GetLocation(start + errorOffset));
            }

            tokenEnd = start + close.Span.End;

            return input[open.Span.End..close.SpanStart];
        }
    }
}
