/********************************************************************************
* TokenizedTemplate.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Exceptions;
    using Lexer;

    /// <summary>
    /// Retains a template's zero-offset body and extracted headers before composition.
    /// </summary>
    /// <remarks>
    /// <see cref="Usings"/> may contain duplicates. During composition, <c>TemplateComposer.AppendUsings</c>
    /// removes duplicates.
    /// </remarks>
    internal readonly struct TokenizedTemplate(IReadOnlyList<Token> body, IReadOnlyList<NameSyntax> usings, ExtendsToken? extends)
    {
        public IReadOnlyList<Token> Body { get; } = body;

        public IReadOnlyList<NameSyntax> Usings { get; } = usings;

        public ExtendsToken? Extends { get; } = extends;

        /// <summary>
        /// Extracts the normalized preamble and effective body from a tokenized source.
        /// </summary>
        public static TokenizedTemplate Create(SourceReader source, CSharpParseOptions? parseOptions, CancellationToken cancellation)
        {
            DiagnosticBag diagnostics = new();
            List<Token> tokens = [.. Lexer.Tokenize(source, diagnostics, 0, parseOptions, cancellation)];

            if (diagnostics.HasErrors)
                throw SourceException.FromDiagnostics(diagnostics.ToReadOnlyList());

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
