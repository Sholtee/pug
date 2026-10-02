/********************************************************************************
* TokenizedTemplate.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Retains a template's zero-offset body and extracted headers before composition.
    /// </summary>
    internal sealed record TokenizedTemplate(IReadOnlyList<Token> Body, IReadOnlyList<NameSyntax> Usings, ExtendsToken? Extends)
    {
        /// <summary>
        /// Extracts the normalized preamble and effective body from a tokenized source.
        /// </summary>
        public static TokenizedTemplate Create(SourceReader source, CancellationToken cancellation)
        {
            List<Token> tokens = [.. Lexer.Tokenize(source, cancellationToken: cancellation)];

            KeyedList<string, NameSyntax> usings = new(static ns => ns.ToFullString(), StringComparer.Ordinal);

            int index = 0;
            bool hasHeader = false;

            while (true)
            {
                if (tokens[index] is NewlineToken or SilentCommentToken)
                    index++;
                else if (tokens[index] is UsingToken @using)
                {
                    NameSyntax usingName = @using
                        .Value
                        .WithoutTrivia()
                        .NormalizeWhitespace();

                    if (!usings.Contains(usingName))
                        usings.Add(usingName);

                    hasHeader = true;
                    index++;
                }
                else
                    break;
            }

            ExtendsToken? extends = tokens[index] as ExtendsToken;

            if (extends is not null)
            {
                hasHeader = true;

                do
                    index++;
                while (tokens[index] is NewlineToken or SilentCommentToken);
            }

            if (hasHeader)
                tokens.RemoveRange(0, index);

            return new TokenizedTemplate(tokens, usings, extends);
        }
    }
}
