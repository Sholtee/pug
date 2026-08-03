/********************************************************************************
* Tokens.Call.cs                                                                *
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
    /// Represents a <c>call</c> token for invoking a mixin.
    /// </summary>
    /// <example><code><![CDATA[+list(new[] { "one", "two" })]]></code></example>
    internal sealed record CallToken : NamedMixinToken<ArgumentListSyntax>
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '+')
                return false;

            // spaces are allowed between the + and the mixin name
            int nameStart = source.Skip(1, c_inlineWhitespaceCharacters) + 1;

            ReadOnlySpan<char> name = source.Read(nameStart, source.Skip(nameStart, c_nameCharacters));
            if (name.IsEmpty)
                return false;

            int tokenEnd = nameStart + name.Length;
            ArgumentListSyntax? arguments = null;

            // spaces are allowed between the mixin name and (
            int argumentsStart = tokenEnd + source.Skip(tokenEnd, c_inlineWhitespaceCharacters);

            if (source.Peek(argumentsStart) is '(')
            {
                arguments = ReadParenthesizedSyntax
                (
                    source,
                    argumentsStart,
                    SyntaxFactory.ParseArgumentList,
                    out int argumentsEnd
                );
                tokenEnd = argumentsEnd;
            }

            // Whitespace immediately before a line boundary belongs to the call.
            // Leaving it behind would make the line-end registration reject an
            // otherwise complete mixin invocation.
            int trailingWhitespaces = source.Skip(tokenEnd, c_inlineWhitespaceCharacters);

            if (source.IsEndOfLine(tokenEnd + trailingWhitespaces))
                tokenEnd += trailingWhitespaces;

            tokens.Add
            (
                new CallToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Name = name.ToString(),
                    InputList = arguments,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer)
        {
            writer.WriteInline("+");
            writer.WriteInline(Name);

            if (InputList is { } arguments)
                writer.WriteInline(arguments.ToFullString());
        }
    }
}
