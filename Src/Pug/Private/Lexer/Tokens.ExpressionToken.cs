/********************************************************************************
* Tokens.ExpressionToken.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    /// <summary>
    /// Base type for tokens that carry C# expressions.
    /// </summary>
    internal abstract record ExpressionToken : Token
    {
        /// <summary>
        /// Gets the <see cref="ExpressionSyntax"/> captured by the token.
        /// </summary>
        public required CSharpSyntax<ExpressionSyntax> Expression { get; init; }
    }
}
