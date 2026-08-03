/********************************************************************************
* Tokens.Mixin.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Represents a <c>mixin</c> token for declaring a reusable Pug mixin.
    /// </summary>
    /// <example><code><![CDATA[mixin list(string[] items)]]></code></example>
    internal sealed record MixinToken : NamedMixinToken<ParameterListSyntax>
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            const string c_keyword = "mixin";

            SourceReader source = state.Source;

            if (!source.Read(0, c_keyword.Length).Equals(c_keyword.AsSpan(), StringComparison.Ordinal))
                return false;

            int nameStart = c_keyword.Length + source.Skip(c_keyword.Length, c_inlineWhitespaceCharacters);
            if (nameStart == c_keyword.Length)
                return false;

            ReadOnlySpan<char> name = source.Read(nameStart, source.Skip(nameStart, c_nameCharacters));
            if (name.IsEmpty)
                return false;

            int tokenEnd = nameStart + name.Length;
            ParameterListSyntax? parameters = null;

            // spaces are allowed between the mixin name and (
            int parametersStart = tokenEnd + source.Skip(tokenEnd, c_inlineWhitespaceCharacters);

            if (source.Peek(parametersStart) is '(')
            {
                parameters = ReadParenthesizedSyntax
                (
                    source,
                    parametersStart,
                    SyntaxFactory.ParseParameterList,
                    out int parametersEnd
                );

                if
                (
                    parameters.Parameters.Any
                    (
                        static parameter => parameter is
                        // ([Attribute] string value)
                        { AttributeLists.Count: > 0 } or

                        // (ref string value), (params string[] values), etc.
                        { Modifiers.Count: > 0 }
                    )
                )
                    throw new SourceException(Resources.MixinToken_InvalidParameters, source.GetLocation(parametersStart + parameters.OpenParenToken.SpanStart), source.Document);

                tokenEnd = parametersEnd;
            }

            tokenEnd += source.Skip(tokenEnd, c_inlineWhitespaceCharacters);

            tokens.Add
            (
                new MixinToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Name = name.ToString(),
                    InputList = parameters,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer)
        {
            writer.WriteInline("mixin ");
            writer.WriteInline(Name);

            if (InputList is { } parameters)
                writer.WriteInline(parameters.ToFullString());
        }
    }
}
