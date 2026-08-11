/********************************************************************************
* Tokens.StartTagInterpolation.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>#[</c> token that opens an inline tag interpolation.
    /// </summary>
    /// <example><code><![CDATA[p This is #[strong important].]]></code></example>
    internal sealed record StartTagInterpolationToken : Token
    {
        private const string c_prefix = "#[";

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!source.Read(0, c_prefix.Length).Equals(c_prefix, StringComparison.OrdinalIgnoreCase))
                return false;

            tokens.Add
            (
                new StartTagInterpolationToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    End = source.Consume(c_prefix.Length)
                }
            );

            return true;
        }

        public override void WriteTo(ITextOutput output) => output.Write(c_prefix);
    }
}
