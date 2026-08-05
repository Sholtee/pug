/********************************************************************************
* Tokens.Extends.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Represents an <c>extends</c> token for template inheritance.
    /// </summary>
    /// <example><code><![CDATA[extends layout.pug]]></code></example>
    internal sealed record ExtendsToken : KeywordValueToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            const string c_keyword = "extends";

            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, c_keyword, out string value, out int valueStart, out int tokenEnd))
                return false;

            EnsureKeywordValueNotEmpty(source, c_keyword, value, valueStart);

            if (state.Indentation.CurrentIndent > 0)
                throw new SourceException(Resources.ExtendsTokenProcessor_ExtendsMustBeTopLevel, source.Location, source.Document);

            tokens.Add
            (
                new ExtendsToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write("extends ");
            output.Write(Value);
        }
    }
}
