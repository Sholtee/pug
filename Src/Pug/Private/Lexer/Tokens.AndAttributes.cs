/********************************************************************************
* Tokens.AndAttributes.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Recognizes the unsupported legacy <c>&amp;attributes(...)</c> syntax and reports its replacement.
    /// </summary>
    internal abstract record AndAttributesToken : Token
    {
        private const string c_operator = "&attributes(";

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!source.Read(0, c_operator.Length).Equals(c_operator, StringComparison.Ordinal))
                return false;

            throw new SourceException(Resources.AndAttributesToken_Unsupported, source.Location, source.Document);
        }
    }
}
