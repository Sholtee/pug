/********************************************************************************
* Tokens.Class.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents a <c>class</c> token emitted by dot class shorthand.
    /// </summary>
    /// <example><code><![CDATA[a.button]]></code></example>
    internal sealed record ClassToken : ValueToken
    {
        public static bool TryTokenize(LexerState state, out ClassToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not '.')
                return false;

            int nameLength = source.Skip(1, c_nameCharacters);
            if (nameLength is 0)
                return false;

            if (source.Skip(1, c_insignificantNameCharacters) == nameLength)
                return false;

            token = new ClassToken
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
            output.Write(".");
            output.Write(Value);
        }
    }
}
