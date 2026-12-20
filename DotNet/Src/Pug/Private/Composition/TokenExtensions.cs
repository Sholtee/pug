/********************************************************************************
* TokenExtensions.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Provides <see cref="Token"/> extensions for combining token streams from different templates.
    /// </summary>
    internal static class TokenExtensions
    {
        extension(Token token)
        {
            public Token Rebase(int offset) => offset is not 0 && token is IndentationToken indentation
                ? indentation with { Width = indentation.Width + offset }
                : token;
        }
    }
}
