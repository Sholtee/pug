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
    using Lexer;

    /// <summary>
    /// Retains a template's zero-offset body and extracted headers before composition.
    /// </summary>
    /// <remarks>
    /// <see cref="Usings"/> may contain duplicates. During composition, <see cref="TemplateComposer"/>
    /// removes duplicates.
    /// </remarks>
    internal readonly struct TokenizedTemplate
    (
        IReadOnlyList<Token> body,
        IReadOnlyCollection<NameSyntax> usings,
        ExtendsToken? extends,
        IReadOnlyCollection<SourceDiagnostic> diagnostics,
        bool isValid
    )
    {
        /// <summary>
        /// Gets the source tokens remaining after header extraction, including any opaque recovery markers.
        /// </summary>
        public IReadOnlyList<Token> Body { get; } = body;

        /// <summary>
        /// Gets the normalized namespace imports extracted from the source preamble, retaining duplicates.
        /// </summary>
        public IReadOnlyCollection<NameSyntax> Usings { get; } = usings;

        /// <summary>
        /// Gets the recognized inheritance directive from the source header, or <see langword="null"/> when none was extracted.
        /// </summary>
        public ExtendsToken? Extends { get; } = extends;

        /// <summary>
        /// Gets a read-only snapshot of the lexing diagnostics belonging only to this source.
        /// </summary>
        /// <remarks>
        /// The shared <see cref="DiagnosticBag"/> collects diagnostics from every source in one pipeline invocation.
        /// </remarks>
        public IReadOnlyCollection<SourceDiagnostic> Diagnostics { get; } = diagnostics;

        /// <summary>
        /// Gets whether this source's lexing diagnostics contain no errors, regardless of errors from other sources.
        /// </summary>
        public bool IsValid { get; } = isValid;

        /// <summary>
        /// Reports lexing diagnostics into the shared bag and extracts trustworthy headers.
        /// </summary>
        /// <remarks>
        /// The first error marker ends header recognition and remains in the body with all following tokens.
        /// The retained diagnostic snapshot belongs only to this source.
        /// </remarks>
        public static TokenizedTemplate Create(SourceReader source, DiagnosticBag diagnostics, CSharpParseOptions? parseOptions, CancellationToken cancellation)
        {
            int
                diagnosticCheckpoint = diagnostics.Count,
                errorCheckpoint = diagnostics.ErrorCount;

            List<Token> tokens = [.. Lexer.Tokenize(source, diagnostics, 0, parseOptions, cancellation)];
            List<NameSyntax> usings = [];

            ExtendsToken? extends = null;
            int index = 0;

            while (index < tokens.Count)
            {
                switch (tokens[index])
                {
                    case NewlineToken or SilentCommentToken:
                        index++;
                        continue;

                    case UsingToken @using when extends is null:
                        usings.Add(@using.Value.WithoutTrivia().NormalizeWhitespace());
                        index++;
                        continue;

                    case ExtendsToken parent when extends is null:
                        extends = parent;
                        index++;
                        continue;
                }

                break;
            }

            // The first token that cannot be extracted, including ErrorToken, and every
            // following token remain in the recovered body.
            if (usings.Count > 0 || extends is not null)
                tokens.RemoveRange(0, index);

            return new TokenizedTemplate
            (
                tokens,
                usings,
                extends,
                diagnostics.ToReadOnlyList(diagnosticCheckpoint),
                diagnostics.ErrorCount == errorCheckpoint
            );
        }
    }
}
