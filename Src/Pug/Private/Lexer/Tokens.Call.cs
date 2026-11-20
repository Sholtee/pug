/********************************************************************************
* Tokens.Call.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents a <c>call</c> token for invoking a mixin.
    /// </summary>
    /// <example><code><![CDATA[+list(new[] { "one", "two" })]]></code></example>
    internal sealed record CallToken : NamedMixinToken<ArgumentListSyntax>
    {
        /// <summary>
        /// Gets the call arguments together with their original source spans.
        /// </summary>
        public required IReadOnlyList<CSharpSyntax<ArgumentSyntax>> SourceArguments { get; init; }

        public static TokenizationResult TryTokenize(LexerState state, out CallToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not '+')
                return TokenizationResult.NoMatch;

            // spaces are allowed between the + and the mixin name
            int nameStart = source.Skip(1, c_inlineWhitespaceCharacters) + 1;

            ReadOnlySpan<char> name = source.Read(nameStart, source.Skip(nameStart, c_nameCharacters));
            if (name.IsEmpty)
                return TokenizationResult.NoMatch;

            int
                tokenEnd = nameStart + name.Length,
                // spaces are allowed between the mixin name and (
                argumentsStart = tokenEnd + source.Skip(tokenEnd, c_inlineWhitespaceCharacters);

            ArgumentListSyntax? arguments = null;

            IReadOnlyList<CSharpSyntax<ArgumentSyntax>> sourceArguments = [];

            if (source.Peek(argumentsStart) is '(')
            {
                if
                (
                    !TryReadParenthesizedSyntax
                    (
                        state,
                        argumentsStart,
                        SyntaxFactory.ParseArgumentList,
                        out arguments,
                        out int argumentsEnd
                    )
                )
                    return TokenizationResult.Error;

                sourceArguments =
                [
                    ..arguments.Arguments.Select
                    (
                        argument => new CSharpSyntax<ArgumentSyntax>(source, argumentsStart, argument)
                    )
                ];

                tokenEnd = argumentsEnd;
            }

            // Whitespace immediately before a line boundary belongs to the call.
            // Leaving it behind would make the line-end registration reject an
            // otherwise complete mixin invocation.
            int trailingWhitespaces = source.Skip(tokenEnd, c_inlineWhitespaceCharacters);

            if (source.IsEndOfLine(tokenEnd + trailingWhitespaces))
                tokenEnd += trailingWhitespaces;

            token = new CallToken
            {
                Name = name.ToString(),
                InputList = arguments,
                SourceArguments = sourceArguments,
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(tokenEnd)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write("+");
            output.Write(Name);

            if (InputList is { } arguments)
                output.Write(arguments.ToFullString());
        }
    }
}
