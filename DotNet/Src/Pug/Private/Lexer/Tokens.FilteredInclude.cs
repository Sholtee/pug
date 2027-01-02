/********************************************************************************
* Tokens.FilteredInclude.cs                                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Introduces a filtered include and captures the filter name.
    /// </summary>
    /// <example><code><![CDATA[include:markdown]]></code></example>
    internal sealed record FilteredIncludeToken : FilterToken // Deriving from FilterToken lets the composer pass this token directly to the parser as a filter.
    {
        private const string c_prefix = "include:";

        public static TokenizationResult TryTokenize(LexerState state, out FilteredIncludeToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!source.Read(0, c_prefix.Length).Equals(c_prefix, StringComparison.Ordinal))
                return TokenizationResult.NoMatch;

            int nameLength = source.Skip(c_prefix.Length, c_nameCharacters);
            if (nameLength is 0)
            {
                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.ExpectedToken,
                    string.Format(Resources.Culture, Resources.Token_Expected, nameof(FilterToken)),
                    source.GetLocation(c_prefix.Length),
                    source.Document
                );
                return TokenizationResult.Error;
            }

            token = new FilteredIncludeToken
            {
                Value = source.Read(c_prefix.Length, nameLength).ToString(),
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(c_prefix.Length + nameLength)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(c_prefix);
            output.Write(Value);
        }
    }
}
