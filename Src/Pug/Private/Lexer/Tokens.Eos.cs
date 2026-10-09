/********************************************************************************
* Tokens.Eos.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>eos</c> token emitted at the end of the source.
    /// </summary>
    /// <example><code><![CDATA[p Done]]></code></example>
    internal sealed record EosToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not -1)
                return TokenizationResult.NoMatch;

            for (IndentationContext indentation = state.Indentation; indentation.CurrentIndent > 0; indentation.PopIndent())
                // EOF has no line-break prefix to consume, but each outdent still
                // marks the indentation column it closes.
                tokens.Add
                (
                    new OutdentToken
                    {
                        SourceSpan = new
                        (
                            source.Document,
                            new SourceLocation(source.Location.Line, indentation.CurrentIndent),
                            new SourceLocation(source.Location.Line, indentation.CurrentIndent + 1)
                        ),
                        Width = state.IndentationOffset + indentation.NextIndent
                    }
                );

            tokens.Add
            (
                new EosToken
                {
                    SourceSpan = new
                    (
                        source.Document,
                        source.Location,
                        source.Location
                    )
                }
            );

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
        }
    }
}
