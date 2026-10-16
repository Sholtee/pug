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
        private IReadOnlyList<Token> ReadLiteralInclude(IncludePathToken include, ISet<TemplateReference> dependencies)
        {
            TemplateReference source = ResolveSource(include.Value, include);

            // Record literal dependencies before opening, without adding them to the active reference chain.
            dependencies.Add(source);

            using SourceReader reader = OpenSource(source, include);

            SourceLocation start = reader.Location;
            string content = reader.ReadToEnd();

            return
            [
                new StartPipelessTextToken
                {
                    SourceSpan = include.SourceSpan
                },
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
                },
                new EosToken
                {
                    SourceSpan = new SourceSpan(reader.Document, reader.Location, reader.Location)
                }
            ];
        }

        /// <summary>
        /// Composes one include while preserving its source locations and namespace discovery order.
        /// </summary>
        private IReadOnlyList<Token> ComposeTemplateInclude(IncludeToken include, ISet<NameSyntax> usings, ISet<TemplateReference> dependencies)
        {
            CompositionResult fragment = ComposeFragment
            (
                ResolveSource(include.Value, include),
                include,
                dependencies
            );

            AppendUsings(fragment.Template.Usings, usings);
            return fragment.Template.Tokens;
        }

        /// <summary>
        /// Expands includes in an effective template body, retaining the enclosing stream's terminal token.
        /// </summary>
        /// <param name="template">The template snapshot after inheritance has been applied, if any.</param>
        /// <param name="usings">Normalized imports accumulated so far; newly discovered imports are appended once.</param>
        /// <param name="dependencies">Sources encountered by this fragment, including cached transitive dependencies.</param>
        /// <remarks>
        /// Include slots retain the insertion indentation independently of inserted output.
        /// </remarks>
        /// <param name="unexpectedBlock">The first standalone block to reject in source order, if any.</param>
        private IReadOnlyList<Token> ComposeIncludes(TokenizedTemplate template, ISet<NameSyntax> usings, ISet<TemplateReference> dependencies, BlockToken? unexpectedBlock)
        {
            while (template.Includes.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();

                TokenizedTemplate.IncludeSlot include = template.Includes[0];

                if (unexpectedBlock is not null && include.Declaration.SourceSpan.Start.Line >= unexpectedBlock.SourceSpan.Start.Line)
                    throw new SourceException(SourceDiagnosticOrigin.Composition, Resources.TemplateTokenReader_UnexpectedBlock, unexpectedBlock.SourceSpan.Start, unexpectedBlock.SourceSpan.Document);

                IReadOnlyList<Token> content = include.Declaration is IncludePathToken includePath
                    ? ReadLiteralInclude(includePath, dependencies)
                    : ComposeTemplateInclude((IncludeToken) include.Declaration, usings, dependencies);

                template = include.Replace(content, cancellationToken);
            }

            if (unexpectedBlock is not null)
                throw new SourceException(SourceDiagnosticOrigin.Composition, Resources.TemplateTokenReader_UnexpectedBlock, unexpectedBlock.SourceSpan.Start, unexpectedBlock.SourceSpan.Document);

            return template.Body;
        }
    }
}
