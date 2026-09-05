/********************************************************************************
* ComposedTemplate.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Contains the complete composition result, independent of the source readers.
    /// </summary>
    /// <param name="Tokens">The effective tokens, ending with the entry end-of-source token.</param>
    /// <param name="Usings">The distinct normalized namespaces in first-discovery order.</param>
    internal sealed record ComposedTemplate(IReadOnlyList<Token> Tokens, IReadOnlyList<NameSyntax> Usings);
}
