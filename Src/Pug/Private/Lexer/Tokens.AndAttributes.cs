/********************************************************************************
* Tokens.AndAttributes.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Lexer
{
    using Exceptions;
    using Properties;

    /// <summary>
    /// Recognizes the unsupported legacy <c>&amp;attributes(...)</c> syntax and reports its replacement.
    /// </summary>
    internal abstract record AndAttributesToken : Token
    {
        private const string c_operator = "&attributes(";

        public static bool TryTokenize(LexerState state, out AndAttributesToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!source.Read(0, c_operator.Length).Equals(c_operator, StringComparison.Ordinal))
                return false;

            throw new SourceException(Resources.AndAttributesToken_Unsupported, source.Location, source.Document);
        }
    }
}
