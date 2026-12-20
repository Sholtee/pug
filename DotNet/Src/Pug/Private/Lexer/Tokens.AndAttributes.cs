/********************************************************************************
* Tokens.AndAttributes.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Recognizes the unsupported legacy <c>&amp;attributes(...)</c> syntax and reports its replacement.
    /// </summary>
    internal abstract record AndAttributesToken : Token
    {
        private const string c_operator = "&attributes(";

        public static TokenizationResult TryTokenize(LexerState state, out AndAttributesToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!source.Read(0, c_operator.Length).Equals(c_operator, StringComparison.Ordinal))
                return TokenizationResult.NoMatch;

            state.Diagnostics.AddLexerError(DiagnosticCode.UnsupportedAndAttributes, Resources.AndAttributesToken_Unsupported, source.Location, source.Document);
            return TokenizationResult.Error;
        }
    }
}
