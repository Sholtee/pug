/********************************************************************************
* Tokens.Mixin.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>mixin</c> token for declaring a reusable Pug mixin.
    /// </summary>
    /// <example><code><![CDATA[mixin list(string[] items)]]></code></example>
    internal sealed record MixinToken : NamedMixinToken
    {
        /// <summary>
        /// Gets the <see cref="ParameterListSyntax"/> captured by the token, or <see langword="null" /> when none was provided.
        /// </summary>
        public required ParameterListSyntax? Parameters { get; init; }

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            const string c_keyword = "mixin";

            SourceReader source = state.Source;

            if (!source.Read(0, c_keyword.Length).Equals(c_keyword.AsSpan(), StringComparison.Ordinal))
                return false;

            int nameStart = c_keyword.Length + source.Skip(c_keyword.Length, c_inlineWhitespaceCharacters);
            if (nameStart == c_keyword.Length)
                return false;

            ReadOnlySpan<char> name = source.Read(nameStart, source.Skip(nameStart, c_nameCharacters));
            if (name.IsEmpty)
                return false;

            int tokenEnd = nameStart + name.Length;
            ParameterListSyntax? parameters = null;

            // spaces are allowed between the mixin name and (
            int parametersStart = tokenEnd + source.Skip(tokenEnd, c_inlineWhitespaceCharacters);

            if (source.Peek(parametersStart) is '(')
            {
                parameters = ReadParenthesizedSyntax
                (
                    source,
                    parametersStart,
                    SyntaxFactory.ParseParameterList,
                    out int parametersEnd
                );
                tokenEnd = parametersEnd;
            }

            tokenEnd += source.Skip(tokenEnd, c_inlineWhitespaceCharacters);

            tokens.Add
            (
                new MixinToken
                {
                    Start = source.Location,
                    Name = name.ToString(),
                    Parameters = parameters,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }
    }
}
