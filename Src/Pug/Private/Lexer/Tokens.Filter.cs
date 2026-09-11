/********************************************************************************
* Tokens.Filter.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents a <c>filter</c> token for a named text filter.
    /// </summary>
    /// <example><code><![CDATA[:markdown]]></code></example>
    internal record FilterToken : ValueToken
    {
        public static bool TryTokenize(LexerState state, out FilterToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not ':')
                return false;

            int nameLength = source.Skip(1, c_nameCharacters);
            if (nameLength is 0)
                return false;

            token = new FilterToken
            {
                Value = source.Read(1, nameLength).ToString(),
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(nameLength + 1)
                )
            };

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(":");
            output.Write(Value);
        }
    }
}
