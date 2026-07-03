/********************************************************************************
* Tokens.Eos.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>eos</c> token emitted at the end of the source.
    /// </summary>
    /// <example><code><![CDATA[p Done]]></code></example>
    internal sealed record EosToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not -1)
                return TokenizationFailure.Instance;

            List<Token> tokens = [];
            
            for (IndentationContext indentation = state.Indentation; indentation.CurrentIndent > 0; indentation.PopIndent())
                // EOF has no line-break prefix to consume, but each outdent still
                // marks the indentation column it closes.
                tokens.Add
                (
                    new OutdentToken
                    {
                        Start = new Location(source.Location.Line, indentation.CurrentIndent),
                        End = new Location(source.Location.Line, indentation.CurrentIndent + 1)
                    }
                );  

            tokens.Add
            (
                new EosToken
                {
                    Start = source.Location,
                    End = source.Location
                }
            );

            return new TokenizationSuccess(tokens);
        }
    }
}
