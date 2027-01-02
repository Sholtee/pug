/********************************************************************************
* Tokens.Extends.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Represents an <c>extends</c> token for template inheritance.
    /// </summary>
    /// <example><code><![CDATA[extends layout.pug]]></code></example>
    internal sealed record ExtendsToken : KeywordValueToken
    {
        private const string c_keyword = "extends";

        public static TokenizationResult TryTokenize(LexerState state, out ExtendsToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, c_keyword, out KeywordValue value))
                return TokenizationResult.NoMatch;

            if (!ValidateKeywordValue(state, c_keyword, value))
                return TokenizationResult.Error;

            if (state.Indentation.CurrentIndent > 0)
            {
                state.Diagnostics.AddLexerError(DiagnosticCode.ExtendsMustBeTopLevel, Resources.TemplateTokenReader_ExtendsMustBeTopLevel, source.Location, source.Document);
                return TokenizationResult.Error;
            }

            token = new ExtendsToken
            {
                Value = value.Text,
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(value.TokenEnd)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write($"{c_keyword} ");
            output.Write(Value);
        }
    }
}
