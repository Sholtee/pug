/********************************************************************************
* ComposedTemplate.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Contains fully composed tokens and namespace imports, independent of the source readers.
    /// </summary>
    internal readonly struct ComposedTemplate(IReadOnlyList<Token> tokens, IReadOnlyCollection<NameSyntax> usings)
    {
        /// <summary>
        /// The effective tokens, ending with exactly one end-of-source token from the entry template.
        /// </summary>
        public IReadOnlyList<Token> Tokens { get; } = tokens;

        /// <summary>
        /// The distinct normalized namespaces.
        /// </summary>
        public IReadOnlyCollection<NameSyntax> Usings { get; } = usings;

        /// <summary>
        /// Appends this template's content at the requested indentation without its terminal end-of-source token.
        /// </summary>
        /// <remarks>
        /// The stored tokens remain unchanged so the template can be reused at other insertion points.
        /// </remarks>
        public void AppendContentTo(IList<Token> output, int indentationWidth, CancellationToken cancellationToken)
        {
            for (int tokenIndex = 0; tokenIndex < Tokens.Count - 1; tokenIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                output.Add(Tokens[tokenIndex].Rebase(indentationWidth));
            }
        }
    }
}
