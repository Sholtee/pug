/********************************************************************************
* Nodes.Case.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    /// <summary>
    /// Represents one <c>when</c> or <c>default</c> section. A null body falls through to the next section.
    /// </summary>
    internal sealed record PugCaseSection(PugSourceSpan Source, ExpressionSyntax? Value, PugBlock? Body);

    /// <summary>
    /// Represents a PUG case statement.
    /// </summary>
    internal sealed record PugCaseNode(PugSourceSpan Source, ExpressionSyntax Value, IReadOnlyList<PugCaseSection> Sections) : PugNode(Source)
    {
        private static PugBlock? ParseSectionBody(PugParser parser) =>
            parser.TryParseOptionalBody(out PugBlock body) ? body : null;

        /// <summary>
        /// Parses a case statement after its introducing token has been consumed.
        /// </summary>
        public static PugCaseNode Parse(PugParser parser, CaseToken token)
        {
            IReadOnlyList<PugCaseSection> sections = parser.ParseRequiredBody(token, () =>
            {
                List<PugCaseSection> result = [];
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
                                new PugCaseSection
                                (
                                    PugSourceSpan.From(branch),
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
                                new PugCaseSection
                                (
                                    PugSourceSpan.From(@default),
                                    null,
                                    ParseSectionBody(parser)
                                )
                            );
                            break;

                        default:
                            parser.Unexpected(parser.Current);
                            break;
                    }
                }
            });

            return new PugCaseNode(PugSourceSpan.From(token), token.Expression, sections);
        }
    }
}
