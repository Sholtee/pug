/********************************************************************************
* Tokens.DynamicTag.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents an <c>interpolation</c> token for a dynamic tag expression.
    /// </summary>
    /// <example><code><![CDATA[#{tagName} Dynamic tag]]></code></example>
    internal sealed record DynamicTagToken : ExpressionToken
    {
        public static bool TryTokenize(LexerState state, out DynamicTagToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not '#' || source.Peek(1) is not '{')
                return false;

            token = new DynamicTagToken
            {
                Expression = ExpressionReader.Read(source, 2, '}', out int tokenEnd),
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(tokenEnd)
                )
            };

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write("#{");
            output.Write(Expression.Syntax.ToFullString());
            output.Write("}");
        }
    }
}
