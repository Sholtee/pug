/********************************************************************************
* Nodes.Case.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Represents one <c>when</c> or <c>default</c> section. A null body falls through to the next section.
    /// </summary>
    internal sealed record CaseSection(SourceSpan Source, ExpressionSyntax? Value, Block? Body);

    /// <summary>
    /// Represents a PUG case statement.
    /// </summary>
    internal sealed record CaseNode(SourceSpan Source, ExpressionSyntax Value, IReadOnlyList<CaseSection> Sections) : Node(Source)
    {
        private static Block? ParseSectionBody(Parser parser) =>
            parser.TryParseOptionalBody(out Block body) ? body : null;

        /// <summary>
        /// Parses a case statement after its introducing token has been consumed.
        /// </summary>
        public static CaseNode Parse(Parser parser, CaseToken token)
        {
            IReadOnlyList<CaseSection> sections = parser.ParseRequiredBody(token, () =>
            {
                List<CaseSection> result = [];
                bool hasDefault = false;

                while (true)
                {
                    parser.SkipNewlines();

                    if (parser.Current is OutdentToken)
                        return result;

                    switch (parser.Current)
                    {
                        case WhenToken branch:
                            parser.Consume<WhenToken>();
                            result.Add
                            (
                                new CaseSection
                                (
                                    SourceSpan.From(branch),
                                    branch.Expression,
                                    ParseSectionBody(parser)
                                )
                            );
                            break;

                        case DefaultToken @default when !hasDefault:
                            parser.Consume<DefaultToken>();
                            hasDefault = true;
                            result.Add
                            (
                                new CaseSection
                                (
                                    SourceSpan.From(@default),
                                    null,
                                    ParseSectionBody(parser)
                                )
                            );
                            break;

                        default:
                            parser.Unexpected(parser.Current!);
                            break;
                    }
                }
            });

            return new CaseNode(SourceSpan.From(token), token.Expression, sections);
        }
    }
}
