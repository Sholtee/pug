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
        #region Private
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

            int errorOffset = GetErrorOffset();

            if (errorOffset >= 0)
                throw new LexerException(Resources.ValueToken_InvalidExpression, source.GetLocation(start + errorOffset));

            tokenEnd = start + close.Span.End;

            // The caller invokes this method only after verifying source.Peek(start) is '(',
            // so open represents a real source token and cannot be missing.
            return input[open.Span.End..close.SpanStart];

            int GetErrorOffset()
            {
                // A missing closing token already supplies the most useful insertion point,
                // so avoid enumerating Roslyn diagnostics unless the list is structurally complete.
                if (close.IsMissing)
                    return close.SpanStart;

                if (arguments.GetDiagnostics().FirstOrDefault(diagnostic => diagnostic.Severity is DiagnosticSeverity.Error && diagnostic.Location.SourceSpan.Start < close.Span.End) is { } diagnostic)
                    return diagnostic.Location.SourceSpan.Start;

                return -1;
            }
        }
        #endregion

        /// <summary>
        /// Gets the comma-separated C# arguments, or <see langword="null" /> when none were provided.
        /// </summary>
        public required string? Arguments { get; init; }

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;
            const string c_spaces = " \t";

            if (source.Peek(0) is not '+')
                return false;

            // spaces are allowed between the + and the mixin name
            int nameStart = source.Skip(1, c_spaces) + 1;

            ReadOnlySpan<char> name = source.Read(nameStart, source.Skip(nameStart, c_nameCharacters));
            if (name.IsEmpty)
                return false;

            int tokenEnd = nameStart + name.Length;

            string? arguments = null;

            // spaces are allowed between the mixin name and (
            int argumentsStart = tokenEnd + source.Skip(tokenEnd, c_spaces);

            if (source.Peek(argumentsStart) is '(')
            {
                arguments = ReadArguments(source, argumentsStart, out int argumentsEnd);
                tokenEnd = argumentsEnd;
            }

            // Whitespace immediately before a line boundary belongs to the call.
            // Leaving it behind would make the line-end registration reject an
            // otherwise complete mixin invocation.
            int trailingWhitespaces = source.Skip(tokenEnd, c_spaces);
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
    }
}
