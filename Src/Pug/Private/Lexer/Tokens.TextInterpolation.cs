/********************************************************************************
* Tokens.TextInterpolation.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>interpolated-code</c> token inside text interpolation.
    /// </summary>
    /// <example><code><![CDATA[p Hello #{name}]]></code></example>
    internal sealed record TextInterpolationToken : RenderedValueToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            bool mustEscape;

            switch (source.Peek(0))
            {
                case '#':
                    mustEscape = true;
                    break;

                case '!':
                    mustEscape = false;
                    break;

                default:
                    return false;
            }

            if (source.Peek(1) is not '{')
                return false;

            tokens.Add
            (
                new TextInterpolationToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Expression = ReadExpression(source, 2, '}', out int tokenEnd),
                    End = source.Consume(tokenEnd),
                    MustEscape = mustEscape
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer)
        {
            writer.BeginTextInterpolation();
            writer.WriteInline(MustEscape ? "#{" : "!{");
            writer.WriteInline(Expression.ToFullString());
            writer.WriteInline("}");
        }
    }
}
