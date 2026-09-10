/********************************************************************************
* Tokens.TextInterpolation.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents an <c>interpolated-code</c> token inside text interpolation.
    /// </summary>
    /// <example><code><![CDATA[p Hello #{name}]]></code></example>
    internal sealed record TextInterpolationToken : RenderedValueToken
    {
        public static bool TryTokenize(LexerState state, out TextInterpolationToken token)
        {
            token = null!;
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

            token = new TextInterpolationToken
            {
                Expression = ExpressionReader.Read(source, 2, '}', out int tokenEnd),
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(tokenEnd)
                ),
                MustEscape = mustEscape
            };

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(MustEscape ? "#{" : "!{");
            output.Write(Expression.Syntax.ToFullString());
            output.Write("}");
        }
    }
}
