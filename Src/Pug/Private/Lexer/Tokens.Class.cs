/********************************************************************************
* Tokens.Class.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>class</c> token emitted by dot class shorthand.
    /// </summary>
    /// <example><code><![CDATA[a.button]]></code></example>
    internal sealed record ClassToken : ValueToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '.')
                return false;

            int nameLength = source.Skip(1, c_nameCharacters);
            if (nameLength is 0)
                return false;

            if (source.Skip(1, c_insignificantNameCharacters) == nameLength)
                return false;

            tokens.Add
            (
                new ClassToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Value = source.Read(1, nameLength).ToString(),
                    End = source.Consume(nameLength + 1)
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer)
        {
            writer.WriteInline(".");
            writer.WriteInline(Value);
        }
    }
}
