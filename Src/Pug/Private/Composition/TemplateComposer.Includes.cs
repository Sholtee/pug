/********************************************************************************
* TemplateComposer.Includes.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Exceptions;
    using Lexer;
    using Properties;

    internal sealed partial class TemplateComposer
    {
        /// <summary>
        /// Supplies filtered includes as literal pipeless text without interpreting their content as PUG.
        /// </summary>
        private void AppendLiteralInclude(IncludePathToken include, IList<Token> output, ISet<TemplateReference> dependencies)
        {
            TemplateReference source = ResolveSource(include.Value, include);

            // Record literal dependencies before opening, without adding them to the active reference chain.
            dependencies.Add(source);

            using SourceReader reader = OpenSource(source, include);

            SourceLocation start = reader.Location;
            string content = reader.ReadToEnd();

            // Begin the filter's pipeless text body.
            output.Add
            (
                new StartPipelessTextToken
                {
                    SourceSpan = include.SourceSpan
                }
            );

            // Pass the included content as a string literal without lexing it as PUG.
            output.Add
            (
                new TextInterpolationToken
                {
                    SourceSpan = new SourceSpan(reader.Document, start, reader.Location),
                    Expression = new CSharpSyntax<ExpressionSyntax>
                    (
                        SyntaxFactory.LiteralExpression
                        (
                            SyntaxKind.StringLiteralExpression,
                            SyntaxFactory.Literal(content)
                        ),
                        null
                    ),
                    MustEscape = true
                }
            );
        }

        /// <summary>
        /// Appends one completed include while preserving its source locations and namespace discovery order.
        /// </summary>
        private void AppendTemplateInclude
        (
            IncludeToken include,
            int indentationWidth,
            IList<Token> output,
            ISet<NameSyntax> usings,
            ISet<TemplateReference> dependencies
        )
        {
            CompositionResult fragment = ComposeFragment
            (
                ResolveSource(include.Value, include),
                include,
                dependencies
            );

            AppendUsings(fragment.Template.Usings, usings);

            // Skip the included template's end-of-source token so parsing continues after the include.
            for (int tokenIndex = 0; tokenIndex < fragment.Template.Tokens.Count - 1; tokenIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Adjust indentation for this include location without modifying the cached tokens.
                output.Add
                (
                    fragment.Template.Tokens[tokenIndex].Rebase(indentationWidth)
                );
            }
        }

        /// <summary>
        /// Expands includes in an effective template body, retaining the enclosing stream's terminal token.
        /// </summary>
        /// <param name="tokens">The zero-offset body after inheritance has been applied, if any.</param>
        /// <param name="usings">Normalized imports accumulated so far; newly discovered imports are appended once.</param>
        /// <param name="dependencies">Sources encountered by this fragment, including cached transitive dependencies.</param>
        /// <remarks>
        /// Indentation follows the input stream rather than inserted output.
        /// </remarks>
        private IReadOnlyList<Token> ComposeIncludes(IReadOnlyList<Token> tokens, ISet<NameSyntax> usings, ISet<TemplateReference> dependencies)
        {
            List<Token> output = new(tokens.Count);

            for (int tokenIndex = 0, currentIndentationWidth = 0; tokenIndex < tokens.Count; tokenIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                Token token = tokens[tokenIndex];

                switch (token)
                {
                    // Header extraction and inheritance have already consumed valid extends and block
                    // directives. Any that survive here are invalid body directives, as in a standalone block.
                    case BlockToken block:
                        throw new SourceException(SourceDiagnosticOrigin.Composition, Resources.TemplateTokenReader_UnexpectedBlock, block.SourceSpan.Start, block.SourceSpan.Document);

                    case ExtendsToken extends:
                        throw new SourceException(SourceDiagnosticOrigin.Composition, Resources.TemplateTokenReader_InvalidExtends, extends.SourceSpan.Start, extends.SourceSpan.Document);

                    case IncludePathToken includePath:
                        AppendLiteralInclude(includePath, output, dependencies);
                        continue;

                    case IncludeToken include:
                        AppendTemplateInclude(include, currentIndentationWidth, output, usings, dependencies);
                        continue;

                    case IndentationToken indentation:
                        currentIndentationWidth = indentation.Width;
                        break;
                }

                output.Add(token);
            }

            return output;
        }
    }
}
