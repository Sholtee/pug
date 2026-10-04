/********************************************************************************
* TokenizedTemplate.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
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
    /// <remarks>
    /// <see cref="Usings"/> may contain duplicates. During composition, <c>TemplateComposer.AppendUsings</c>
    /// removes duplicates.
    /// </remarks>
    internal sealed record TokenizedTemplate(IReadOnlyList<Token> Body, IReadOnlyList<NameSyntax> Usings, ExtendsToken? Extends)
    {
        /// <summary>
        /// Extracts the normalized preamble and effective body from a tokenized source.
        /// </summary>
        public static TokenizedTemplate Create(SourceReader source, CancellationToken cancellation)
        {
            List<Token> tokens = [.. Lexer.Tokenize(source, cancellationToken: cancellation)];

            List<NameSyntax> usings = [];

            int index = 0;

            while (true)
            {
                if (tokens[index] is NewlineToken or SilentCommentToken)
                    index++;
                else if (tokens[index] is UsingToken @using)
                {
                    usings.Add
                    (
                        @using.Value.WithoutTrivia().NormalizeWhitespace()
                    );

                    index++;
                }
                else
                    break;
            }

            ExtendsToken? extends = tokens[index] as ExtendsToken;

            if (extends is not null)
            {
                do
                    index++;
                while (tokens[index] is NewlineToken or SilentCommentToken);
            }

            if (usings.Count > 0 || extends is not null)
                tokens.RemoveRange(0, index);

            return new TokenizedTemplate(tokens, usings, extends);
        }
    }
}
