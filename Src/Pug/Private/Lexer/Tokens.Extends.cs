/********************************************************************************
* Tokens.Extends.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    using Exceptions;
    using Properties;

    /// <summary>
    /// Represents an <c>extends</c> token for template inheritance.
    /// </summary>
    /// <example><code><![CDATA[extends layout.pug]]></code></example>
    internal sealed record ExtendsToken : KeywordValueToken
    {
        private const string c_keyword = "extends";

        public static bool TryTokenize(LexerState state, out ExtendsToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, c_keyword, out string value, out int valueStart, out int tokenEnd))
                return false;

            EnsureKeywordValueNotEmpty(source, c_keyword, value, valueStart);

            if (state.Indentation.CurrentIndent > 0)
                throw new SourceException(Resources.TemplateTokenReader_ExtendsMustBeTopLevel, source.Location, source.Document);

            token = new ExtendsToken
            {
                Value = value,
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
            output.Write($"{c_keyword} ");
            output.Write(Value);
        }
    }
}
