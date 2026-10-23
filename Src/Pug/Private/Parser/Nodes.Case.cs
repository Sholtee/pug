/********************************************************************************
* Nodes.Case.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Represents one <c>when</c> or <c>default</c> section. A null body falls through to the next section.
    /// </summary>
    internal sealed record CaseSection(SourceSpan Source, CSharpSyntax<ExpressionSyntax>? Value, Block? Body);

    /// <summary>
    /// Represents a PUG case statement.
    /// </summary>
    internal sealed record CaseNode(SourceSpan Source, CSharpSyntax<ExpressionSyntax> Value, IReadOnlyList<CaseSection> Sections) : Node(Source)
    {
        #region Private
        private static CaseNode ParseCore(Parser parser)
        {
            CaseToken token = parser.Consume<CaseToken>();
            parser.ConsumeRequiredIndent(token);

            List<CaseSection> sections = [];
            bool hasDefault = false;
            Func<Parser, CaseSection> parseSection = ParseSection;

            while (true)
            {
                parser.SkipNewlines();

                if (parser.TryConsume<OutdentToken>(out _))
                    return new CaseNode(token.SourceSpan, token.Expression, sections);

                if (parser.Current is null or EosToken)
                    parser.Expected<OutdentToken>(token);

                CaseSection? section = parser.ParseWithRecovery
                (
                    parseSection,
                    // A rejected owner or opaque damage may have alternatives, but later case sections remain independent.
                    parser.Current is ConditionToken or EachToken or ErrorToken ? ConditionalNode.IsDependentBranch : null
                );
                if (section is not null)
                    sections.Add(section);
            }

            static Block? ParseSectionBody(Parser parser) => parser.TryParseOptionalBody(out Block? body) ? body : null;

            CaseSection ParseSection(Parser p)
            {
                switch (p.Current)
                {
                    case WhenToken branch:
                        p.Consume<WhenToken>();
                        return new CaseSection(branch.SourceSpan, branch.Expression, ParseSectionBody(p));

                    case DefaultToken @default when !hasDefault:
                        p.Consume<DefaultToken>();
                        hasDefault = true;
                        return new CaseSection(@default.SourceSpan, null, ParseSectionBody(p));

                    default:
                        p.Unexpected(p.Current!);
                        return null!;
                }
            }
        }
        #endregion

        /// <summary>
        /// Identifies sections belonging to an abandoned case.
        /// </summary>
        public static bool IsDependentSection(Token token) => token is WhenToken or DefaultToken;

        /// <summary>
        /// Parses a case statement, recovering from failure at its opening token.
        /// </summary>
        public static CaseNode? Parse(Parser parser) => parser.ParseWithRecovery(ParseCore, IsDependentSection);
    }
}
