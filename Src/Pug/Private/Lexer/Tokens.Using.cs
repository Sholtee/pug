/********************************************************************************
* Tokens.Using.cs                                                              *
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
    /// Represents a C# namespace import declared in the template preamble.
    /// </summary>
    internal sealed record UsingToken : KeywordValueToken<NameSyntax>
    {
        #region Private
        private static NameSyntax ParseNamespace(SourceReader source, string value, int valueStart)
        {
            NameSyntax name = SyntaxFactory.ParseName
            (
                value,
                offset: 0,
                consumeFullText: true
            );

            int? errorOffset = name.IsMissing
                ? 0
                : name
                    .GetDiagnostics()
                    .FirstOrDefault(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error)?
                    .Location.SourceSpan.Start;

            if (errorOffset is { } offset)
            {
                if (offset is 0 && name.Span.End > 0)
                {
                    ReadOnlySpan<char> trailingValue = value.AsSpan(name.Span.End);
                    int trailingTokenOffset = name.Span.End + trailingValue.Length - trailingValue.TrimStart().Length;

                    // Roslyn may attach an unexpected trailing token as skipped trivia and
                    // report the diagnostic on the valid expression at offset zero. Point at
                    // the first non-whitespace character after that parsed expression instead.
                    if (trailingTokenOffset < value.Length)
                        offset = trailingTokenOffset;
                }

                throw new SourceException
                (
                    Resources.UsingToken_InvalidNamespace,
                    // Adding start converts the selected input-relative offset to a SourceReader offset.
                    source.GetLocation(valueStart + offset),
                    source.Document
                );
            }

            return name;
        }
        #endregion

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            const string c_keyword = "using";

            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, c_keyword, out string value, out int valueStart, out int tokenEnd))
                return false;

            EnsureKeywordValueNotEmpty(source, c_keyword, value, valueStart);

            tokens.Add
            (
                new UsingToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Value = ParseNamespace(source, value, valueStart),
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer)
        {
            writer.WriteInline("using ");
            writer.WriteInline(Value.ToFullString());
        }
    }
}
