/********************************************************************************
* IncludeComposer.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Exceptions;
    using Lexer;
    using Properties;

    /// <summary>
    /// Expands surviving include directives and rebases composed fragments at their insertion points.
    /// </summary>
    /// <param name="composeTemplate">Composes an included template at zero indentation, including its terminal token.</param>
    /// <param name="openLiteralSource">Opens a literal source whose reader this composer will dispose.</param>
    /// <param name="cancellationToken">Cancels token traversal and fragment insertion.</param>
    internal sealed class IncludeComposer(Func<IncludeToken, ComposedTemplate> composeTemplate, Func<IncludePathToken, SourceReader> openLiteralSource, CancellationToken cancellationToken)
    {
        #region Private
        /// <summary>
        /// Supplies filtered includes as literal pipeless text without interpreting their content as PUG.
        /// </summary>
        private void AppendLiteralInclude(IncludePathToken include, List<Token> output)
        {
            using SourceReader reader = openLiteralSource(include);

            string content = reader.ReadUntil(0, []).ToString();

            // The mode boundary belongs to the include directive; the literal content belongs to the
            // included document. Preserve both locations so downstream diagnostics retain their origin.
            output.Add
            (
                new StartPipelessTextToken
                {
                    SourceSpan = include.SourceSpan
                }
            );

            output.Add
            (
                new TextInterpolationToken
                {
                    // ReadUntil buffers without consuming. Capture the start before Consume advances
                    // through the content, including its line breaks, to obtain the complete source span.
                    SourceSpan = new SourceSpan
                    (
                        reader.Document,
                        reader.Location,
                        reader.Consume(content.Length)
                    ),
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
        private void AppendTemplateInclude(IncludeToken include, int indentationWidth, List<Token> output, KeyedList<string, NameSyntax> usings)
        {
            ComposedTemplate fragment = composeTemplate(include);

            foreach (NameSyntax @using in fragment.Usings)
                if (!usings.Contains(@using.ToFullString()))
                    usings.Add(@using);

            // Skip the included template's end-of-source token so parsing continues after the include.
            for (int tokenIndex = 0; tokenIndex < fragment.Tokens.Count - 1; tokenIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Adjust indentation for this include location without modifying the cached tokens.
                output.Add
                (
                    fragment.Tokens[tokenIndex].Rebase(indentationWidth)
                );
            }
        }
        #endregion

        /// <summary>
        /// Expands includes in an effective template body, retaining the enclosing stream's terminal token.
        /// </summary>
        /// <param name="tokens">The zero-offset body after inheritance has been applied, if any.</param>
        /// <param name="usings">Normalized imports accumulated so far; newly discovered imports are appended once.</param>
        /// <remarks>
        /// Indentation follows the input stream rather than inserted output. For example, if an include
        /// beneath a tag ends with deeply nested content, a following sibling include still mounts beneath
        /// that tag. Neither the inserted fragment nor a recursive Compose call changes this call's cursor.
        /// </remarks>
        public IReadOnlyList<Token> Compose(IReadOnlyList<Token> tokens, KeyedList<string, NameSyntax> usings)
        {
            List<Token> output = [];

            for (int tokenIndex = 0, currentIndentationWidth = 0, tokenCount = tokens.Count; tokenIndex < tokenCount; tokenIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                Token token = tokens[tokenIndex];

                switch (token)
                {
                    // Header extraction and inheritance have already consumed valid extends and block
                    // directives. Any that survive here are invalid body directives, as in a standalone block.
                    case BlockToken block:
                        throw new SourceException(Resources.TemplateTokenReader_UnexpectedBlock, block.SourceSpan.Start, block.SourceSpan.Document);

                    case ExtendsToken extends:
                        throw new SourceException(Resources.TemplateTokenReader_InvalidExtends, extends.SourceSpan.Start, extends.SourceSpan.Document);

                    case IncludePathToken includePath:
                        AppendLiteralInclude(includePath, output);
                        continue;

                    case IncludeToken include:
                        AppendTemplateInclude(include, currentIndentationWidth, output, usings);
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
