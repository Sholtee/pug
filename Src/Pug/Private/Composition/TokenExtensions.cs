/********************************************************************************
* TokenExtensions.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Composition
{
    using Lexer;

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
