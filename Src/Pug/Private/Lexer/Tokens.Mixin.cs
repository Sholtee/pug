/********************************************************************************
* Tokens.Mixin.cs                                                               *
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
    /// Represents a <c>mixin</c> token for declaring a reusable Pug mixin.
    /// </summary>
    /// <example><code><![CDATA[mixin list(string[] items)]]></code></example>
    internal sealed record MixinToken : ValueToken
    {
        #region Private
        private static string ReadParameters(SourceReader source, int start, out int tokenEnd)
        {
            string input = source.ReadUntil(start, "\r\n").ToString();

            ParameterListSyntax parameters = SyntaxFactory.ParseParameterList
            (
                input,
                offset: 0,
                options: CSharpParseOptions.Default,
                consumeFullText: false
            );

            SyntaxToken
                open = parameters.OpenParenToken,
                close = parameters.CloseParenToken;

            Diagnostic? diagnostic = parameters.GetDiagnostics().FirstOrDefault
            (
                diagnostic =>
                    diagnostic.Severity == DiagnosticSeverity.Error &&
                    diagnostic.Location.SourceSpan.Start < close.Span.End
            );

            if (close.IsMissing || diagnostic is not null)
            {
                // The caller invokes this method only after verifying source.Peek(start) is '(',
                // so open represents a real source token and cannot be missing.
                //
                // Roslyn reports positions relative to input. Prefer the first diagnostic; otherwise,
                // use the zero-width insertion point of the missing closing token. Adding start below
                // converts that input-relative offset to an offset in the SourceReader.
                int errorOffset = diagnostic?.Location.SourceSpan.Start ?? close.SpanStart;

                throw new LexerException(Resources.ValueToken_InvalidExpression, source.GetLocation(start + errorOffset));
            }

            tokenEnd = start + close.Span.End;

            return input[open.Span.End..close.SpanStart];
        }
        #endregion

        /// <summary>
        /// Gets the comma-separated C# parameters, or <see langword="null" /> when no parameter list was provided.
        /// </summary>
        public required string? Parameters { get; init; }

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            const string c_spaces = " \t";

            SourceReader source = state.Source;
            const string c_keyword = "mixin";

            if (!source.Read(0, c_keyword.Length).Equals(c_keyword.AsSpan(), StringComparison.Ordinal))
                return false;

            int nameStart = c_keyword.Length + source.Skip(c_keyword.Length, c_spaces);
            if (nameStart == c_keyword.Length)
                return false;

            ReadOnlySpan<char> name = source.Read(nameStart, source.Skip(nameStart, c_nameCharacters));
            if (name.IsEmpty)
                return false;

            int tokenEnd = nameStart + name.Length;
            string? parameters = null;

            int parametersStart = tokenEnd + source.Skip(tokenEnd, c_spaces);

            if (source.Peek(parametersStart) is '(')
            {
                parameters = ReadParameters(source, parametersStart, out int parametersEnd);
                tokenEnd = parametersEnd;
            }

            tokenEnd += source.Skip(tokenEnd, c_spaces);

            tokens.Add
            (
                new MixinToken
                {
                    Start = source.Location,
                    Value = name.ToString(),
                    Parameters = parameters,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }
    }
}
