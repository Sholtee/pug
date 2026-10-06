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
    /// Contains fully composed tokens and namespace imports, independent of the source readers.
    /// </summary>
    /// <param name="tokens">The effective tokens, ending with exactly one end-of-source token from the entry template.</param>
    /// <param name="usings">The distinct normalized namespaces in first-discovery order.</param>
    internal readonly struct ComposedTemplate(IReadOnlyList<Token> tokens, IReadOnlyCollection<NameSyntax> usings)
    {
        public IReadOnlyList<Token> Tokens { get; } = tokens;

        public IReadOnlyCollection<NameSyntax> Usings { get; } = usings;
    }
}
