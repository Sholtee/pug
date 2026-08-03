/********************************************************************************
* Tokens.Tag.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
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
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            int tokenEnd = source.Skip(0, c_wordCharacters);
            if (tokenEnd is 0)
                return false;

            tokenEnd += source.Skip(tokenEnd, c_nameCharacters + ":");

            while (source.Peek(tokenEnd - 1) is '-' or ':')
                tokenEnd--;

            ReadOnlySpan<char> tagName = source.Read(0, tokenEnd);
            int namespaceSeparator = tagName.IndexOf(':');

            if (namespaceSeparator >= 0)
            {
                int additionalNamespaceSeparator = tagName[(namespaceSeparator + 1)..].IndexOf(':');
                if (additionalNamespaceSeparator >= 0)
                    throw new SourceException
                    (
                        Resources.TagToken_MultipleNamespaceSeparators,
                        source.GetLocation(namespaceSeparator + additionalNamespaceSeparator + 1),
                        source.Document
                    );
            }

            tokens.Add
            (
                new TagToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Value = tagName.ToString(),
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer) => writer.WriteInline(Value);
    }
}
