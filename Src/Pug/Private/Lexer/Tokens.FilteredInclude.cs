/********************************************************************************
* Tokens.FilteredInclude.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Lexer
{
    using Exceptions;
    using Properties;

    /// <summary>
    /// Introduces a filtered include and captures the filter name.
    /// </summary>
    /// <example><code><![CDATA[include:markdown]]></code></example>
    internal sealed record FilteredIncludeToken : FilterToken // Deriving from FilterToken lets the composer pass this token directly to the parser as a filter.
    {
        private const string c_prefix = "include:";

        public static bool TryTokenize(LexerState state, out FilteredIncludeToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!source.Read(0, c_prefix.Length).Equals(c_prefix, StringComparison.Ordinal))
                return false;

            int nameLength = source.Skip(c_prefix.Length, c_nameCharacters);

            if (nameLength is 0)
                throw new SourceException
                (
                    string.Format(Resources.Culture, Resources.Token_Expected, nameof(FilterToken)),
                    source.GetLocation(c_prefix.Length),
                    source.Document
                );

            token = new FilteredIncludeToken
            {
                Value = source.Read(c_prefix.Length, nameLength).ToString(),
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(c_prefix.Length + nameLength)
                )
            };

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(c_prefix);
            output.Write(Value);
        }
    }
}
