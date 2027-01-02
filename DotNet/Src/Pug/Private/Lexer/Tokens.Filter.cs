/********************************************************************************
* Tokens.Filter.cs                                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents a <c>filter</c> token for a named text filter.
    /// </summary>
    /// <example><code><![CDATA[:markdown]]></code></example>
    internal record FilterToken : ValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state, out FilterToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not ':')
                return TokenizationResult.NoMatch;

            int nameLength = source.Skip(1, c_nameCharacters);
            if (nameLength is 0)
                return TokenizationResult.NoMatch;

            token = new FilterToken
            {
                Value = source.Read(1, nameLength).ToString(),
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(nameLength + 1)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(":");
            output.Write(Value);
        }
    }
}
