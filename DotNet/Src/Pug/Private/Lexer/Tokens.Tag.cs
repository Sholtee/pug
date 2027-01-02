/********************************************************************************
* Tokens.Tag.cs                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Represents a <c>tag</c> token for an element name.
    /// A tag name may be an XML qualified name consisting of a namespace prefix and
    /// local name separated by a single <c>:</c> character.
    /// </summary>
    /// <example>
    /// <code><![CDATA[p Hello]]></code>
    /// <code><![CDATA[svg:path]]></code>
    /// </example>
    internal sealed record TagToken : ValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state, out TagToken token)
        {
            const char c_namespaceSeparator = ':';

            token = null!;
            SourceReader source = state.Source;

            int tokenEnd = source.Skip(0, c_significantNameCharacters + c_digits);
            if (tokenEnd is 0)
                return TokenizationResult.NoMatch;

            tokenEnd += source.Skip(tokenEnd, c_nameCharacters + c_namespaceSeparator);

            while (source.Peek(tokenEnd - 1) is '-' or c_namespaceSeparator)
                tokenEnd--;

            string tagName = source.Read(0, tokenEnd).ToString();
            int
                namespaceSeparator = tagName.IndexOf(c_namespaceSeparator),
                additionalNamespaceSeparator = namespaceSeparator < 0
                    ? -1
                    : tagName.IndexOf(c_namespaceSeparator, namespaceSeparator + 1);

            if (additionalNamespaceSeparator >= 0)
            {
                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.MultipleTagNamespaceSeparators,
                    Resources.TagToken_MultipleNamespaceSeparators,
                    source.GetLocation(additionalNamespaceSeparator),
                    source.Document
                );
                return TokenizationResult.Error;
            }

            // The first word character survives trimming, and any remaining ':' has a character after it.
            // Both parts are nonempty, and only their first characters need validation.
            if
            (
                c_significantNameCharacters.IndexOf(tagName[0]) < 0 ||
                (namespaceSeparator >= 0 && c_significantNameCharacters.IndexOf(tagName[namespaceSeparator + 1]) < 0)
            )
            {
                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.InvalidTagName,
                    Resources.TagToken_InvalidTagName,
                    source.Location,
                    source.Document
                );
                return TokenizationResult.Error;
            }

            token = new TagToken
            {
                Value = tagName,
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(tokenEnd)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output) => output.Write(Value);
    }
}
